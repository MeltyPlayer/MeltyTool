using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.cmb.mats;

[BinarySchema]
public partial struct ColorCombinerStage : IBinaryConvertible {
  public TexCombinerSource Source { get; set; }
  public TexCombinerColorOp Operand { get; set; }
}

[BinarySchema]
public partial struct AlphaCombinerStage : IBinaryConvertible {
  public TexCombinerSource Source { get; set; }
  public TexCombinerAlphaOp Operand { get; set; }
}

[BinarySchema]
public sealed partial class Combiner : IBinaryConvertible {
  public TexCombineMode combinerModeColor;
  public TexCombineMode combinerModeAlpha;
  public TexCombineScale scaleColor;
  public TexCombineScale scaleAlpha;
  public TexBufferSource bufferColor;
  public TexBufferSource bufferAlpha;

  [StructOfArrays]
  [ElementCount(3)]
  public ColorCombinerStage[] colorStages;

  [StructOfArrays]
  [ElementCount(3)]
  public AlphaCombinerStage[] alphaStages;

  public int constColorIndex;
}