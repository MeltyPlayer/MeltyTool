using System.IO;

using fin.image;

using grezzo.image;
using grezzo.schema.cmb;

using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.ctxb;

[BinarySchema]
[Endianness(Endianness.LittleEndian)]
public partial class Ctxb : IBinaryConvertible {
  [ProvideToContext]
  [Ignore]
  public required Version Version { get; init; }

  public CtxbHeader Header { get; } = new();
  public CtxbTexChunk Chunk { get; } = new();
}

[BinarySchema]
[Magic("ctxb")]
public sealed partial class CtxbHeader : IChildOf<Ctxb>, IBinaryConvertible {
  public Ctxb Parent { get; set; }

  [WSizeOfStream]
  public int CtxbSize { get; private set; }

  private readonly uint texCount_ = 1;
  private readonly uint padding_ = 0;

  [WPointerTo(nameof(Parent.Chunk))]
  public int ChunkOffset { get; private set; }

  [WPointerTo(nameof(Parent.Chunk.Entry.Data))]
  public int DataOffset { get; private set; }
}

[BinarySchema]
[Magic("tex ")]
public sealed partial class CtxbTexChunk : IBinaryConvertible {
  private readonly int chunkSize_ = 0x30;

  private readonly uint texCount_ = 1;

  public CtxbTexEntry Entry { get; } = new();
}

[BinarySchema]
public sealed partial class CtxbTexEntry : IBinaryConvertible {
  [InjectFromContext]
  private Version version_ { get; set; }

  [WElementCountOf(nameof(Data))]
  private uint dataLength_;

  public ushort mimapCount { get; private set; }

  [IntegerFormat(IntegerType.Byte)]
  public bool IsEtc1 { get; private set; }

  [IntegerFormat(IntegerType.Byte)]
  public bool IsCubemap { get; private set; }

  public ushort Width { get; private set; }
  public ushort Height { get; private set; }
  public GlTextureFormat ImageFormat { get; private set; }
  public uint DataOffset { get; set; }

  [CharCount(16)]
  public string Name { get; private set; }

  [RIf(nameof(version_), IfCompare.GreaterOrEqual, Version.LUIGIS_MANSION_3D)]
  [ElementCount(56)]
  private byte[]? extraPadding_;

  [RElementCount(nameof(dataLength_))]
  public byte[] Data { get; private set; }

  [Ignore]
  private IImage? image_;

  [Ignore]
  public IImage Image => this.image_ ??= this.ReadImage_();

  private IImage ReadImage_() {
    var format = this.ImageFormat;
    var lowerFormat = (GlTextureFormat) ((int) format & 0xFFFF);
    if (lowerFormat is GlTextureFormat.ETC1 or GlTextureFormat.ETC1a4) {
      format = lowerFormat;
    }

    using var br = new SchemaBinaryReader(
        new MemoryStream(this.Data),
        Endianness.LittleEndian);
    return new CmbImageReader(this.Width, this.Height, format).ReadImage(br);
  }
}