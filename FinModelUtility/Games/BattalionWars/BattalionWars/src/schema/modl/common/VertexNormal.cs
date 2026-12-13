using schema.binary;
using schema.binary.attributes;

namespace modl.schema.modl.common;

[BinarySchema]
public partial struct VertexNormal : IBinaryConvertible {
  [NumberFormat(NumberType.SNorm8)]
  public float X { get; set; }

  [NumberFormat(NumberType.SNorm8)]
  public float Y { get; set; }
    
  [NumberFormat(NumberType.SNorm8)]
  public float Z { get; set; }
}