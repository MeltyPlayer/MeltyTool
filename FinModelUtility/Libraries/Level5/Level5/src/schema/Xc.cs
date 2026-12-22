using fin.data.dictionaries;

using level5.decompression;

using schema.binary;
using schema.binary.attributes;

namespace level5.schema;

public record XcFile(string Name, byte[] Data);

[BitFieldSchema(IntegerType.UInt16, AllowUnusedBits = true)]
public partial struct XcFileCountField : IBinaryConvertible {
  [Bits(12)]
  public partial ushort FileCount { get; private set; }
}

[BinarySchema]
[Magic("XPCK")]
[BasePositionScope]
[ProvideToContext]
public sealed partial class Xc : IBinaryDeserializable {
  private XcFileCountField fileCountField_;
  private ushort rawFileInfoOffset_;
  private ushort rawFileTableOffset_;
  private ushort rawDataOffset_;

  /// <summary>
  ///   Size of the file info entry table in 4-byte units (always
  ///   <c>FileCount * 3</c> across 378 PLvsPW XPCK archives, matching
  ///   12-byte <see cref="XcFileInfoEntry"/> entries).
  /// </summary>
  private ushort rawFileInfoSize_;

  private ushort rawFilenameTableSize_;

  [Ignore]
  public int DataOffset => this.rawDataOffset_ * 4;

  [RAtPointer(nameof(rawFileInfoOffset_), BytesPerUnit = 4)]
  [RElementCount(nameof(fileCountField_.FileCount))]
  private XcFileInfoEntry[] fileInfoEntries_;

  [RAtPointer(nameof(rawFileTableOffset_), BytesPerUnit = 4)]
  [RScopedSize(nameof(rawFilenameTableSize_), BytesPerUnit = 4)]
  [StreamTransform<XcNameTableTransform>]
  [RElementCount(nameof(fileCountField_.FileCount))]
  [NullTerminated]
  private string[] fileNames_;

  [Ignore]
  public ListDictionary<string, XcFile> FilesByExtension { get; } = new();

  [RLogic]
  private void ReadNameTable_(IBinaryReader _) {
    var hashToData = new Dictionary<uint, byte[]>(this.fileInfoEntries_.Length);
    foreach (var entry in this.fileInfoEntries_) {
      hashToData.Add(entry.NameCrc, entry.Data);
    }

    this.FilesByExtension.Clear();
    foreach (var name in this.fileNames_) {
      var crc = Crc32.Crc32C(name);
      if (hashToData.TryGetValue(crc, out var data)) {
        this.FilesByExtension.Add(Path.GetExtension(name),
                                  new XcFile(name, data));
      } else {
        Console.WriteLine("Couldn't find " + name + " " + crc.ToString("X"));
      }
    }
  }
}

[BinarySchema]
public sealed partial class XcFileInfoEntry : IBinaryDeserializable {
  [InjectFromContext]
  private Xc parent_ { get; set; }

  public uint NameCrc { get; set; }

  /// <summary>
  ///   Byte offset of this entry's null-terminated name inside the
  ///   decompressed filename table.
  /// </summary>
  private ushort nameOffset_;

  private ushort rawOffset_;
  private ushort rawSize_;
  private byte offsetExt_;
  private byte sizeExt_;

  [Ignore]
  private uint FileDataOffset_
    => (this.rawOffset_ | ((uint) this.offsetExt_ << 16)) * 4;

  [Ignore]
  private int FileDataSize_
    => (int) (this.rawSize_ | ((uint) this.sizeExt_ << 16));

  [RAtPointer(nameof(FileDataOffset_), Base = nameof(parent_.DataOffset))]
  [RElementCount(nameof(FileDataSize_))]
  public byte[] Data { get; set; }
}