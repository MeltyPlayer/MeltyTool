using fin.schema.color;

using gx;

using schema.binary;
using schema.binary.attributes;

namespace sysdolphin.schema.texture;

public enum TObjTevColorIn : byte {
  TEXC = 0x08,
  TEXA = 0x09,
  ONE = 0x0C,
  HALF = 0x0E,
  ZERO = 0x0F,
  KONST_RGB = 0x80,
  KONST_RRR = 0x81,
  KONST_GGG = 0x82,
  KONST_BBB = 0x83,
  KONST_AAA = 0x84,
  TEV0_RGB = 0x85,
  TEV0_AAA = 0x86,
  TEV1_RGB = 0x87,
  TEV1_AAA = 0x88,
}

public enum TObjTevAlphaIn : byte {
  TEXA = 0x04,
  ZERO = 0x07,
  KONST_R = 0x40,
  KONST_G = 0x41,
  KONST_B = 0x42,
  KONST_A = 0x43,
  TEV0_A = 0x44,
  TEV1_A = 0x46,
}

[Flags]
public enum TObjTevActive : uint {
  KONST_R = 1u << 0,
  KONST_G = 1u << 1,
  KONST_B = 1u << 2,
  KONST_A = 1u << 3,
  TEV0_R = 1u << 4,
  TEV0_G = 1u << 5,
  TEV0_B = 1u << 6,
  TEV0_A = 1u << 7,
  TEV1_R = 1u << 8,
  TEV1_G = 1u << 9,
  TEV1_B = 1u << 10,
  TEV1_A = 1u << 11,
  COLOR_TEV = 1u << 30,
  ALPHA_TEV = 1u << 31,
}

/// <summary>
///   Per-TObj TEV combiner stage descriptor (HSD_TObjTevDesc at +0x58 of TObj).
/// </summary>
[BinarySchema]
public sealed partial class TObjTev : IBinaryDeserializable {
  public TevOp ColorOp { get; set; }
  public TevOp AlphaOp { get; set; }
  public TevBias ColorBias { get; set; }
  public TevBias AlphaBias { get; set; }
  public TevScale ColorScale { get; set; }
  public TevScale AlphaScale { get; set; }

  [IntegerFormat(IntegerType.Byte)]
  public bool ColorClamp { get; set; }

  [IntegerFormat(IntegerType.Byte)]
  public bool AlphaClamp { get; set; }

  public TObjTevColorIn ColorA { get; set; }
  public TObjTevColorIn ColorB { get; set; }
  public TObjTevColorIn ColorC { get; set; }
  public TObjTevColorIn ColorD { get; set; }

  public TObjTevAlphaIn AlphaA { get; set; }
  public TObjTevAlphaIn AlphaB { get; set; }
  public TObjTevAlphaIn AlphaC { get; set; }
  public TObjTevAlphaIn AlphaD { get; set; }

  public Rgba32 Konst { get; set; }
  public Rgba32 Tev0 { get; set; }
  public Rgba32 Tev1 { get; set; }

  public TObjTevActive Active { get; set; }
}

