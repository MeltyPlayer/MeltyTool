using System.Numerics;

using schema.binary;

namespace modl.schema.modl.common;

[BinarySchema]
public sealed partial class BwBoundingSphere : IBinaryConvertible {
  public Vector3 Center { get; set; }
  public float Radius { get; set; }
}

