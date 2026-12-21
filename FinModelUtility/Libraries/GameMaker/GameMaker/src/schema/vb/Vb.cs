using System.Numerics;

using schema.binary;
using schema.binary.attributes;


namespace gm.schema.vb;

[BinarySchema]
public sealed partial class Vb : IBinaryConvertible {
  [RUntilEof]
  public (Vector3 Position, Vector2 Uv, uint Unk)[] Vertices { get; set; }
}