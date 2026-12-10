using System.Numerics;

using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.shpa.posi;

[BinarySchema]
public sealed partial class Posi : IBinaryConvertible {
  [RUntilEof]
  public Vector3[] Values { get; private set; }
}