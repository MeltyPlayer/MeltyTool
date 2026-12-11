using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.shpa.norm;

[BinarySchema]
public sealed partial class ShpaNormal : IBinaryConvertible {
  [NumberFormat(SchemaNumberType.SNorm16)]
  public float NrmX { get; set; }

  [NumberFormat(SchemaNumberType.SNorm16)]
  public float NrmY { get; set; }

  [NumberFormat(SchemaNumberType.SNorm16)]
  public float NrmZ { get; set; }


  [NumberFormat(SchemaNumberType.SNorm16)]
  public float TangentX { get; set; }

  [NumberFormat(SchemaNumberType.SNorm16)]
  public float TangentY { get; set; }

  [NumberFormat(SchemaNumberType.SNorm16)]
  public float TangentZ { get; set; }

}