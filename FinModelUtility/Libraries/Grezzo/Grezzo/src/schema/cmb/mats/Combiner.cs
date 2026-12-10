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


  [SequenceLength(3)]
  public TexCombinerSource[] colorSources;

  [SequenceLength(3)]
  public TexCombinerColorOp[] colorOperands;


  [SequenceLength(3)]
  public TexCombinerSource[] alphaSources;

  [SequenceLength(3)]
  public TexCombinerAlphaOp[] alphaOperands;


  public int constColorIndex;
}