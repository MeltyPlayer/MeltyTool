using schema.binary;

namespace grezzo.schema.cmb.luts;

[BinarySchema]
public sealed partial class LutKeyframe : IBinaryConvertible {
  public int Frame;
  public float Value;
  public float InSlope;
  public float OutSlope;
}