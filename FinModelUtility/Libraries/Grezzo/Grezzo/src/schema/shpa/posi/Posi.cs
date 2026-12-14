using System.Numerics;

using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.shpa.posi;

[BinarySchema]
[Magic("posi")]
public sealed partial class Posi : IBinaryConvertible {
  [ScopedSize<uint>(IncludedHeaderBytes = 8)]
  [RUntilEof]
  public Vector3[] Values { get; private set; }
}