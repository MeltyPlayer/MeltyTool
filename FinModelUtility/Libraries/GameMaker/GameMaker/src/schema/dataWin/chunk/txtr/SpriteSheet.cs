using System;
using System.IO;

using fin.image;

using ICSharpCode.SharpZipLib.BZip2;

using schema.binary;
using schema.binary.attributes;

namespace gm.schema.dataWin.chunk.txtr;

/// <summary>
///   Shamelessly stolen from:
///   https://github.com/puggsoy/GMS-Explorer/blob/master/GMS%20Explorer/ChunkItems/SpriteSheet.cs#L11
/// </summary>
[BinarySchema]
public sealed partial class SpriteSheet : IBinaryDeserializable {
  private uint unk0_;
  private uint unk1_;
  private uint fileLength_;
  private uint unk3_;
  private uint unk4_;
  private uint unk5_;
  private uint pngOffset_;

  [RAtPointer(nameof(pngOffset_))]
  [RScopedSize(nameof(fileLength_))]
  [BinaryConverter<Bz2QoiImageConverter>]
  public IImage Image { get; set; }

  /// <summary>
  ///   Shamelessly stolen from:
  ///   https://github.com/UnderminersTeam/UndertaleModTool/blob/f9c17d7116cbc17e63f178350addaeb963ff50c2/UndertaleModLib/Util/GMImage.cs#L36
  /// </summary>
  private readonly struct Bz2QoiImageConverter : IBinaryConverter<IImage> {
    public IImage Read(IBinaryReader br) {
      var header = br.ReadChars(8);
      if (header.AsSpan()[..4] is not "2zoq") {
        throw new NotImplementedException();
      }

      br.Position += 4;
      var compressedBytes = br.ReadBytes(br.Length - br.Position);

      using MemoryStream uncompressedData = new();
      using (MemoryStream compressedData = new(compressedBytes)) {
        BZip2.Decompress(compressedData, uncompressedData, false);
      }

      uncompressedData.Seek(0, SeekOrigin.Begin);
      return QoiConverter.GetImageFromStream(uncompressedData);
    }

    public void Write(IBinaryWriter bw, IImage value)
      => throw new NotSupportedException();
  }
}