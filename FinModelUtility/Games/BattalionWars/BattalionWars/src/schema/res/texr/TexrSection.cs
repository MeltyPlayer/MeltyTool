using schema.binary;
using schema.binary.attributes;

namespace modl.schema.res.texr;

[BinarySchema]
[Magic("TEXR", ReverseBytes = true)]
public sealed partial class TexrSection : IBinaryDeserializable {
  [ScopedSize<uint>]
  private TexrBody_ body_ { get; } = new();

  [Ignore]
  public string FileName => this.body_.FileName;

  [Ignore]
  private List<BwTexrFile>? textures_;

  [Ignore]
  public List<BwTexrFile> Textures
    => this.textures_ ??=
        this.body_.Btf.Bw1?.Entries.Select(e => e.ToFile()).ToList() ??
        this.body_.Btf.Bw2?.Entries.Select(e => e.ToFile()).ToList() ??
        [];

  [BinarySchema]
  private sealed partial class TexrBody_ : IBinaryDeserializable {
    [StringByteCount<int>]
    public string FileName { get; set; } = "";

    public BtfContainer_ Btf { get; } = new();
  }

  [BinarySchema]
  [Chunks(typeof(string), SizeType = IntegerType.UInt32, TagCharCount = 4, ReverseBytes = true)]
  private sealed partial class BtfContainer_ : IBinaryDeserializable {
    [ChunkCase("XBTF")]
    public Bw1BtfSection_? Bw1 { get; set; }

    [ChunkCase("GBTF")]
    public Bw2BtfSection_? Bw2 { get; set; }
  }

  [BinarySchema]
  private sealed partial class Bw1BtfSection_ : IBinaryDeserializable {
    private uint textureCount_;

    [RElementCount(nameof(textureCount_))]
    public Bw1TexrEntry_[] Entries { get; set; } = [];
  }

  [BinarySchema]
  private sealed partial class Bw2BtfSection_ : IBinaryDeserializable {
    private uint textureCount_;

    [RElementCount(nameof(textureCount_))]
    public Bw2TexrEntry_[] Entries { get; set; } = [];
  }

  [BinarySchema]
  private sealed partial class Bw1TexrEntry_ : IBinaryDeserializable {
    [RPosition]
    private long baseOffset_;

    [Magic("TEXT", ReverseBytes = true)]
    private uint textureLength_;

    [RScopedSize(nameof(textureLength_))]
    [CharCount(0x10)]
    private string textureName_ = "";

    public BwTexrFile ToFile()
      => new(this.textureName_, this.baseOffset_, 8 + this.textureLength_);
  }

  [BinarySchema]
  private sealed partial class Bw2TexrEntry_ : IBinaryDeserializable {
    [RPosition]
    private long baseOffset_;

    [Magic("GTXD", ReverseBytes = true)]
    private uint textureLength_;

    [RScopedSize(nameof(textureLength_))]
    [CharCount(0x20)]
    private string textureName_ = "";

    public BwTexrFile ToFile()
      => new(this.textureName_, this.baseOffset_, 8 + this.textureLength_);
  }
}

public record BwTexrFile(string Name, long Position, long Length);