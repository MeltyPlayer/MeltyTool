using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.shpa.norm;

[BinarySchema]
[Magic("norm")]
public sealed partial class Norm : IBinaryConvertible {
  [ScopedSize<uint>(IncludedHeaderBytes = 8)]
  [RUntilEof]
  public ShpaNormal[] Values { get; private set; }
}