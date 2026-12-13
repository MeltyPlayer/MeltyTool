using gx;

using schema.binary;
using schema.binary.attributes;


namespace jsystem.schema.j3dgraph.bmd.mat3;

[BinarySchema]
[PadEnd(1, FillByte = 0xFF)]
public sealed partial class DepthFunction : IDepthFunction, IBinaryConvertible {
  [IntegerFormat(IntegerType.Byte)]
  public bool Enable { get; set; }

  public GxCompareType Func { get; set; }

  [IntegerFormat(IntegerType.Byte)]
  public bool WriteNewValueIntoDepthBuffer { get; set; }
}