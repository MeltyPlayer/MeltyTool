using System.Numerics;

using fin.math.rotations;

namespace sm64.Scripts;

public static class Sm64TransformUtil {
  /// <summary>
  ///   Creates a row-vector rotation matrix matching SM64's
  ///   <c>mtxf_rotate_zxy_and_translate</c> order (Z, then X, then Y).
  /// </summary>
  public static Matrix4x4 CreateZxyRotationMatrix(
      float xDegrees,
      float yDegrees,
      float zDegrees)
    => Matrix4x4.CreateRotationZ(zDegrees * FinTrig.DEG_2_RAD) *
       Matrix4x4.CreateRotationX(xDegrees * FinTrig.DEG_2_RAD) *
       Matrix4x4.CreateRotationY(yDegrees * FinTrig.DEG_2_RAD);
}

