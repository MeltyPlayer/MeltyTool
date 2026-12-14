using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.cmb.qtrs;

[BinarySchema]
public sealed partial class Qtrs : IBinaryConvertible {
  [ElementCount<uint>]
  public BoundingBox[] boundingBoxes { get; private set; }
}