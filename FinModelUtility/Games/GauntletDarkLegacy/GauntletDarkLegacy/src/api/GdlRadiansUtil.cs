using System.Numerics;

using fin.math.rotations;


namespace gdl.api;

public static class GdlRadiansUtil {
  /// <summary>
  ///   Converts world/entity Euler radians matching main.dol 0x0B25F0 (RAM
  ///   0x800BD050; YXZ in native row-vector space, mirrored across X into Fin's
  ///   coordinate space: Qy(-y) * Qx(-x) * Qz(+z)).
  /// </summary>
  public static Quaternion CreateQuaternion(Vector3 xyz)
    => CreateQuaternion(xyz.X, xyz.Y, xyz.Z);

  /// <inheritdoc cref="CreateQuaternion(Vector3)"/>
  public static Quaternion CreateQuaternion(float x, float y, float z) {
    var yawQuaternion = Quaternion.CreateFromAxisAngle(Vector3.UnitY, -y);
    var pitchQuaternion = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -x);
    var rollQuaternion = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, z);
    return yawQuaternion * pitchQuaternion * rollQuaternion;
  }

  /// <summary>
  ///   Converts skeletal/object animation Euler radians into Fin's X-mirrored
  ///   space matching main.dol 0x0049CC (RAM 0x8000F42C):
  ///   - bit 15 clear (0x0B26F4 / RAM 0x800BD154): Qz(+z) * Qy(-y) * Qx(-x)
  ///   - bit 15 set   (0x0B27F4 / RAM 0x800BD254): Qx(-x) * Qy(-y) * Qz(+z)
  /// </summary>
  public static Quaternion CreateSkeletalQuaternion(
      float x,
      float y,
      float z,
      bool useXyzOrder)
    => useXyzOrder
        ? CreateSkeletalXyzQuaternion(x, y, z)
        : CreateSkeletalZyxQuaternion(x, y, z);

  /// <summary>
  ///   Matches main.dol 0x0B26F4 (RAM 0x800BD154, SequenceType bit 15 clear) in
  ///   Fin's X-mirrored space: Qz(+z) * Qy(-y) * Qx(-x).
  /// </summary>
  public static Quaternion CreateSkeletalZyxQuaternion(
      float x,
      float y,
      float z)
    => QuaternionUtil.CreateZyxRadians(-x, -y, z);

  /// <summary>
  ///   Matches main.dol 0x0B27F4 (RAM 0x800BD254, SequenceType bit 15 set) in
  ///   Fin's X-mirrored space: Qx(-x) * Qy(-y) * Qz(+z).
  /// </summary>
  public static Quaternion CreateSkeletalXyzQuaternion(
      float x,
      float y,
      float z)
    => QuaternionUtil.CreateXyz(-x, -y, z);
}