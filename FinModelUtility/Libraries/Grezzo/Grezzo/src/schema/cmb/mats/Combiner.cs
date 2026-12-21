using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.cmb.mats;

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
  public (TexCombinerSource Source, TexCombinerColorOp Operand)[] colorStages;

  [StructOfArrays]
  [ElementCount(3)]
  public (TexCombinerSource Source, TexCombinerAlphaOp Operand)[] alphaStages;

  public int constColorIndex;
}