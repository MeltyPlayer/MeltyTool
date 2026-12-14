using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.cmb.qtrs;

[BinarySchema]
[Magic("qtrs")]
[BasePositionScope]
public sealed partial class Qtrs : IBinaryConvertible {
  [WSizeOfBasePositionScope]
  private uint chunkSize_;

  [ElementCount<uint>]
  public BoundingBox[] boundingBoxes { get; private set; }
}