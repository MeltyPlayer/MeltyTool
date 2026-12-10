using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.shpa.norm;

[BinarySchema]
public sealed partial class Norm : IBinaryConvertible {
  [RUntilEof]
  public ShpaNormal[] Values { get; private set; }
}