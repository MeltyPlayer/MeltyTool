using bar.schema;

using fin.archives;
using fin.io;
using fin.util.streams;

using schema.binary;
using schema.binary.attributes;

namespace bar.api;

public sealed record BarRomFileBundle(IReadOnlyTreeFile MainFile)
    : ISimpleArchiveFileBundle;

/// <summary>
///   Shamelessly stolen from:
///   https://github.com/magcius/noclip.website/blob/main/src/BeetleAdventureRacing/Filesystem.ts
/// </summary>
public sealed partial class BarFileTableImporter
    : BSimpleArchiveImporter<BarRomFileBundle> {
  [BinarySchema]
  [Magic("FORM")]
  private sealed partial class FormSection_ : IBinaryDeserializable {
    [ScopedSize<uint>]
    public Uvft Data { get; } = new();
  }
  protected override void BuildHierarchyAndGetFileStream(
      BarRomFileBundle bundle,
      ISet<IReadOnlyStandaloneFile> fileSet,
      ISimpleArchiveDirectory builderRoot,
      out Stream baseStream,
      out Stream readStream) {
    baseStream = readStream = bundle.MainFile.OpenRead();

    var crc32 = readStream.CalculateCrc32();

    var fileTableOffset = crc32 switch {
        0xf4a97c73 => 0x237d0,
        _ => throw new NotImplementedException(
            $"Unsupported Beetle Adventure Racing ROM crc32: {crc32:0X}")
    };

    readStream.Position = fileTableOffset;

    var romBr = new SchemaBinaryReader(readStream, Endianness.BigEndian);

    var uvft = romBr.ReadNew<FormSection_>().Data;

    romBr.Align(0x10);
    var fileDataOffset = romBr.Position;
    foreach (var uvftFileType in uvft.FileTypes) {
      for (var i = 0; i < uvftFileType.Offsets.Length; ++i) {
        var entryOffset = uvftFileType.Offsets[i];

        uint currentFilePosition;
        uint fileLength;
        if (entryOffset == -1) {
          currentFilePosition = 0;
          fileLength = 0;
        } else {
          currentFilePosition = (uint) (fileDataOffset + entryOffset);
          fileLength = romBr.ScopedReadAt(
              currentFilePosition,
              () => {
                var str = romBr.ReadString(4);
                if (str == "FORM") {
                  return 4 + 4 + romBr.ReadUInt32();
                }

                return (uint) 0;
              });
        }

        var type = uvftFileType.Type.ToLower();
        builderRoot.AddFile(
            $"{type}/{i}.{type}",
            currentFilePosition,
            fileLength);
      }
    }
  }
}