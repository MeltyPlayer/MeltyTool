using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.cmb.qtrs;

[BinarySchema]
public sealed partial class Qtrs : IBinaryConvertible {
  [ElementCount(IntegerType.UInt32)]
  public BoundingBox[] boundingBoxes { get; private set; }
}