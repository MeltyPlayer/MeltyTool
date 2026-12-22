using System.IO;
using fin.io;
using level5.decompression;
using schema.binary;
using schema.binary.attributes;

namespace level5.schema;

/// <summary>
///   Level-5 3DS PICA200 TEV combiner configuration (<c>.cmb</c> / <c>CMBC00</c>).
///   Decoded and uploaded to PICA200 TEXENV registers at ExeFS VA 0x0022BFB0 (file 0x13BFB0),
///   using lookup tables at ExeFS VA 0x001FA7A4..0x001FA844 / 0x0033E024..0x0033E052.
/// </summary>
public sealed partial class Cmb {
  public CmbStage[] Stages { get; }

  public Cmb(IReadOnlyStandaloneFile file) : this(file.ReadAllBytes()) {}

  public Cmb(byte[] rawData) {
    using var er = new SchemaBinaryReader(new MemoryStream(rawData),
                                          Endianness.LittleEndian);
    var file = er.ReadNew<CmbFile_>();
    this.Stages = file.Stages.Select(s => s.ToStage()).ToArray();
  }

  [BinarySchema]
  private sealed partial class CmbFile_ : IBinaryDeserializable {
    private readonly string magic_ = "CMBC00";

    [SkipToPosition(8)]
    private ushort dataOffset_;

    private ushort stageCount_;

    [RAtPointer(nameof(dataOffset_))]
    [StreamTransform<Level5DecompressTransform>]
    [RElementCount(nameof(stageCount_))]
    public CmbStageSchema_[] Stages { get; private set; } = [];
  }

  [BinarySchema]
  [FixedSize(32)]
  private sealed partial class CmbStageSchema_ : IBinaryDeserializable {
    public CmbSource RgbSrc0 { get; private set; }
    public CmbSource RgbSrc1 { get; private set; }
    public CmbSource RgbSrc2 { get; private set; }
    public CmbRgbOperand RgbOp0 { get; private set; }
    public CmbRgbOperand RgbOp1 { get; private set; }
    public CmbRgbOperand RgbOp2 { get; private set; }
    public CmbCombineOp RgbCombineOp { get; private set; }
    public byte RgbScaleShift { get; private set; }
    [IntegerFormat(IntegerType.Byte)]
    public bool RgbBufferUpdate { get; private set; }

    [SkipToPosition(12)]
    public CmbSource AlphaSrc0 { get; private set; }
    public CmbSource AlphaSrc1 { get; private set; }
    public CmbSource AlphaSrc2 { get; private set; }
    public CmbAlphaOperand AlphaOp0 { get; private set; }
    public CmbAlphaOperand AlphaOp1 { get; private set; }
    public CmbAlphaOperand AlphaOp2 { get; private set; }
    public CmbCombineOp AlphaCombineOp { get; private set; }
    public byte AlphaScaleShift { get; private set; }
    [IntegerFormat(IntegerType.Byte)]
    public bool AlphaBufferUpdate { get; private set; }

    [SkipToPosition(24)]
    public uint ConstRgba { get; private set; }

    public CmbStage ToStage() => new(
        RgbSources: [this.RgbSrc0, this.RgbSrc1, this.RgbSrc2],
        RgbOperands: [this.RgbOp0, this.RgbOp1, this.RgbOp2],
        RgbOp: this.RgbCombineOp,
        RgbScale: (byte) (1 << this.RgbScaleShift),
        RgbBufferUpdate: this.RgbBufferUpdate,
        AlphaSources: [this.AlphaSrc0, this.AlphaSrc1, this.AlphaSrc2],
        AlphaOperands: [this.AlphaOp0, this.AlphaOp1, this.AlphaOp2],
        AlphaOp: this.AlphaCombineOp,
        AlphaScale: (byte) (1 << this.AlphaScaleShift),
        AlphaBufferUpdate: this.AlphaBufferUpdate,
        ConstRgba: this.ConstRgba);
  }
}

public sealed record CmbStage(
    CmbSource[] RgbSources,
    CmbRgbOperand[] RgbOperands,
    CmbCombineOp RgbOp,
    byte RgbScale,
    bool RgbBufferUpdate,
    CmbSource[] AlphaSources,
    CmbAlphaOperand[] AlphaOperands,
    CmbCombineOp AlphaOp,
    byte AlphaScale,
    bool AlphaBufferUpdate,
    uint ConstRgba);

public enum CmbSource : byte {
  Previous = 0,
  Constant = 1,
  PrimaryColor = 2,
  Texture0 = 3,
  Texture1 = 4,
  Texture2 = 5,
  Texture3 = 6,
  FragmentPrimaryColor = 7,
  FragmentSecondaryColor = 8,
  PreviousBuffer = 9,
}

public enum CmbRgbOperand : byte {
  Color = 0,
  OneMinusColor = 1,
  Alpha = 2,
  OneMinusAlpha = 3,
  Red = 4,
  OneMinusRed = 5,
  Green = 6,
  OneMinusGreen = 7,
  Blue = 8,
  OneMinusBlue = 9,
}

public enum CmbAlphaOperand : byte {
  Alpha = 0,
  OneMinusAlpha = 1,
  Red = 2,
  OneMinusRed = 3,
  Green = 4,
  OneMinusGreen = 5,
  Blue = 6,
  OneMinusBlue = 7,
}

public enum CmbCombineOp : byte {
  Replace = 0,
  Modulate = 1,
  Add = 2,
  Subtract = 3,
  AddSigned = 4,
  Dot3Rgb = 5,
  Dot3Rgba = 6,
  Interpolate = 7,
  AddMultiply = 8,
  MultiplyAdd = 9,
}
