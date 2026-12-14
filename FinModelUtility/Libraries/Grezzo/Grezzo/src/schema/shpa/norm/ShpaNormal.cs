using System.Numerics;

using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.shpa.norm;

[BinarySchema]
public sealed partial class ShpaNormal : IBinaryConvertible {
  [NumberFormat(NumberType.SNorm16)]
  public Vector3 Normal { get; set; }

  [NumberFormat(NumberType.SNorm16)]
  public Vector3 Tangent { get; set; }
}