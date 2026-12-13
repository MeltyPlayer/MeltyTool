using fin.data.dictionaries;
using fin.compression;

using level5.decompression;

using schema.binary;
using schema.binary.attributes;

using LzssDecompressor = level5.decompression.LzssDecompressor;

namespace level5.schema;

public record XcFile(string Name, byte[] Data);

[BinarySchema]
[BasePositionScope]
[ProvideToContext]
public sealed partial class Xc : IBinaryDeserializable {
  private readonly string magic_ = "XPCK";

  private ushort rawFileCount_;
  private ushort rawFileInfoOffset_;
  private ushort rawFileTableOffset_;
  private ushort rawDataOffset_;
  private ushort unk_;
  private ushort rawFilenameTableSize_;

  [Ignore]
  private int FileCount_ => this.rawFileCount_ & 0xfff;

  [Ignore]
  private int FileInfoOffset_ => this.rawFileInfoOffset_ * 4;

  [Ignore]
  private int FileTableOffset_ => this.rawFileTableOffset_ * 4;

  [Ignore]
  public int DataOffset => this.rawDataOffset_ * 4;

  [Ignore]
  private int FilenameTableSize_ => this.rawFilenameTableSize_ * 4;

  [RAtPointer(nameof(FileInfoOffset_))]
  [RElementCount(nameof(FileCount_))]
  private XcFileInfoEntry[] fileInfoEntries_;

  [RAtPointer(nameof(FileTableOffset_))]
  [RElementCount(nameof(FilenameTableSize_))]
  private byte[] rawNameTable_;

  [Ignore]
  public ListDictionary<string, XcFile> FilesByExtension { get; } = new();

  [RLogic]
  private void ReadNameTable_(IBinaryReader br) {
    var hashToData = new Dictionary<uint, byte[]>();
    foreach (var entry in this.fileInfoEntries_) {
      hashToData.Add(entry.NameCrc, entry.Data);
    }

    if (!new ZlibArrayToArrayDecompressor().TryDecompress(this.rawNameTable_,
                                                         out var nameTable)) {
      nameTable = new LzssDecompressor().Decompress(this.rawNameTable_);
    }

    this.FilesByExtension.Clear();
    using var nt = new SchemaBinaryReader(new MemoryStream(nameTable),
                                          br.Endianness);
    for (int i = 0; i < this.FileCount_; i++) {
      var name = nt.ReadNullTerminatedString();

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
  private short unk_;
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