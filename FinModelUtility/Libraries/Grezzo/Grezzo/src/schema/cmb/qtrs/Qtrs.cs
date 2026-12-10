using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.cmb.qtrs;

[BinarySchema]
public sealed partial class Qtrs : IBinaryConvertible {
  [SequenceLength(SchemaIntegerType.UINT32)]
  public BoundingBox[] boundingBoxes { get; private set; }
}