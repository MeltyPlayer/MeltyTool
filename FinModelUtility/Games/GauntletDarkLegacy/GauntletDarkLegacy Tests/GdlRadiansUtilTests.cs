using System.Numerics;

using gdl.api;

using NUnit.Framework;

namespace gdl;

public sealed class GdlRadiansUtilTests {
  private static readonly Vector3[] TestAngles_ = [
      new(0.31f, 0.57f, -0.83f),
      new(-1.12f, 0.45f, 2.09f),
      new(0.0f, 1.57f, -0.4f),
  ];

  [Test]
  public void TestSkeletalZyxMatchesDol800BD154MirroredAcrossX() {
    var mirrorX = Matrix4x4.CreateScale(-1, 1, 1);

    foreach (var angles in TestAngles_) {
      // main.dol 0x800BD154: row-vector Rx(-x) * Ry(+y) * Rz(-z)
      var nativeMatrix =
          Matrix4x4.CreateRotationX(-angles.X) *
          Matrix4x4.CreateRotationY(angles.Y) *
          Matrix4x4.CreateRotationZ(-angles.Z);
      var expected = mirrorX * nativeMatrix * mirrorX;

      var actual = Matrix4x4.CreateFromQuaternion(
          GdlRadiansUtil.CreateSkeletalZyxQuaternion(
              angles.X,
              angles.Y,
              angles.Z));

      AssertMatricesEqual_(expected, actual);
    }
  }

  [Test]
  public void TestSkeletalXyzMatchesDol800BD254MirroredAcrossX() {
    var mirrorX = Matrix4x4.CreateScale(-1, 1, 1);

    foreach (var angles in TestAngles_) {
      // main.dol 0x800BD254: row-vector Rz(-z) * Ry(+y) * Rx(-x)
      var nativeMatrix =
          Matrix4x4.CreateRotationZ(-angles.Z) *
          Matrix4x4.CreateRotationY(angles.Y) *
          Matrix4x4.CreateRotationX(-angles.X);
      var expected = mirrorX * nativeMatrix * mirrorX;

      var actual = Matrix4x4.CreateFromQuaternion(
          GdlRadiansUtil.CreateSkeletalXyzQuaternion(
              angles.X,
              angles.Y,
              angles.Z));

      AssertMatricesEqual_(expected, actual);
    }
  }

  [Test]
  public void TestWorldYxzMatchesDol800BD050MirroredAcrossX() {
    var mirrorX = Matrix4x4.CreateScale(-1, 1, 1);

    foreach (var angles in TestAngles_) {
      // main.dol 0x800BD050: Q(Y, +y) * Q(X, -x) * Q(Z, -z) => Rz(-z) * Rx(-x) * Ry(+y)
      var nativeMatrix =
          Matrix4x4.CreateRotationZ(-angles.Z) *
          Matrix4x4.CreateRotationX(-angles.X) *
          Matrix4x4.CreateRotationY(angles.Y);
      var expected = mirrorX * nativeMatrix * mirrorX;

      var actual = Matrix4x4.CreateFromQuaternion(
          GdlRadiansUtil.CreateQuaternion(angles));

      AssertMatricesEqual_(expected, actual);
    }
  }

  [Test]
  public void TestCreateSkeletalQuaternionDispatchesByBit15OrderFlag() {
    foreach (var angles in TestAngles_) {
      NUnit.Framework.Assert.That(
          GdlRadiansUtil.CreateSkeletalQuaternion(
              angles.X,
              angles.Y,
              angles.Z,
              false),
          Is.EqualTo(
              GdlRadiansUtil.CreateSkeletalZyxQuaternion(
                  angles.X,
                  angles.Y,
                  angles.Z)));

      NUnit.Framework.Assert.That(
          GdlRadiansUtil.CreateSkeletalQuaternion(
              angles.X,
              angles.Y,
              angles.Z,
              true),
          Is.EqualTo(
              GdlRadiansUtil.CreateSkeletalXyzQuaternion(
                  angles.X,
                  angles.Y,
                  angles.Z)));
    }
  }

  private static void AssertMatricesEqual_(in Matrix4x4 expected,
                                           in Matrix4x4 actual) {
    const float epsilon = 1e-5f;
    for (var r = 0; r < 4; ++r) {
      for (var c = 0; c < 4; ++c) {
        NUnit.Framework.Assert.That(
            actual[r, c],
            Is.EqualTo(expected[r, c]).Within(epsilon));
      }
    }
  }
}

