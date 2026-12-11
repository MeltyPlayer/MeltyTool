using schema.binary;
using schema.binary.attributes;

namespace modl.schema.modl.common;

[BinarySchema]
public partial struct VertexNormal : IBinaryConvertible {
  [NumberFormat(SchemaNumberType.SNorm8)]
  public float X { get; set; }

  [NumberFormat(SchemaNumberType.SNorm8)]
  public float Y { get; set; }
    
  [NumberFormat(SchemaNumberType.SNorm8)]
  public float Z { get; set; }
}