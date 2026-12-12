using System.Numerics;

using schema.binary;

namespace granny3d {
  [BinarySchema]
  public sealed partial class GrannyTransform : IGrannyTransform, IBinaryConvertible {
    public GrannyTransformFlags Flags { get; private set; }
    public Vector3 Position { get; private set; }
    public Quaternion Orientation { get; private set; }
    public Vector3[] ScaleShear { get; } = new Vector3[3];
  }
}
