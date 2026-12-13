using gx;

using schema.binary;
using schema.binary.attributes;


namespace jsystem.schema.j3dgraph.bmd.mat3;

[BinarySchema]
[PadEnd(3, FillByte = 0xFF)]
public sealed partial class AlphaCompare : IAlphaCompare, IBinaryConvertible {
  public GxCompareType Func0 { get; set; }

  [NumberFormat(NumberType.UNorm8)]
  public float Reference0 { get; set; }

  public GxAlphaOp MergeFunc { get; set; }
  public GxCompareType Func1 { get; set; }

  [NumberFormat(NumberType.UNorm8)]
  public float Reference1 { get; set; }
}