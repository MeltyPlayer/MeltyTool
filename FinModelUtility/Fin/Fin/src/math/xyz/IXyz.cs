using System.Numerics;

using readOnly;

namespace fin.math.xyz;

[GenerateReadOnly]
public partial interface IXyz {
  new float X { get; set; }
  new float Y { get; set; }
  new float Z { get; set; }
}

public static class XyzExtensions {
  public static Vector3 AsVector3(this IReadOnlyXyz xyz)
    => new(xyz.X, xyz.Y, xyz.Z);
}