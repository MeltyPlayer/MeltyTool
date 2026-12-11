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


  [ElementCount(3)]
  public TexCombinerSource[] colorSources;

  [ElementCount(3)]
  public TexCombinerColorOp[] colorOperands;


  [ElementCount(3)]
  public TexCombinerSource[] alphaSources;

  [ElementCount(3)]
  public TexCombinerAlphaOp[] alphaOperands;


  public int constColorIndex;
}