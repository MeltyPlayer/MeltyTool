using System.Numerics;
using System.Runtime.CompilerServices;

using fin.math.floats;
using fin.math.rotations;
using fin.model;
using fin.util.asserts;
using fin.util.hash;


namespace fin.math.matrix.four;

public static class SystemMatrix4x4Util {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static unsafe bool IsRoughly(this in Matrix4x4 lhs, in Matrix4x4 rhs) {
    fixed (float* lhsPtr = &lhs.M11) {
      fixed (float* rhsPtr = &rhs.M11) {
        for (var i = 0; i < 4 * 4; ++i) {
          if (!lhsPtr[i].IsRoughly(rhsPtr[i])) {
            return false;
          }
        }
      }
    }

    return true;
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static unsafe int GetRoughHashCode(this in Matrix4x4 mat) {
    var error = FloatsExtensions.EPSILON;

    var hash = FluentHash.Start();
    fixed (float* ptr = &mat.M11) {
      for (var i = 0; i < 4 * 4; ++i) {
        var value = ptr[i].RoundToNearest(error);
        hash = hash.With(value.GetHashCode());
      }
    }

    return hash;
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static Matrix4x4 FromTranslation(in Vector3 translation)
    => Matrix4x4.CreateTranslation(translation);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static Matrix4x4 FromTranslation(float x, float y, float z)
    => Matrix4x4.CreateTranslation(x, y, z);


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static Matrix4x4 FromRotation(IRotation rotation)
    => FromRotation(QuaternionUtil.Create(rotation));

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static Matrix4x4 FromRotation(in Quaternion rotation)
    => Matrix4x4.CreateFromQuaternion(rotation);


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static Matrix4x4 FromScale(in Vector3 scale)
    => Matrix4x4.CreateScale(scale);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static Matrix4x4 FromScale(float scale)
    => Matrix4x4.CreateScale(scale, scale, scale);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static Matrix4x4 FromScale(float scaleX, float scaleY, float scaleZ)
    => Matrix4x4.CreateScale(scaleX, scaleY, scaleZ);


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static Matrix4x4 FromTrs(
      Vector3? translation,
      IRotation? rotation,
      Vector3? scale)
    => FromTrs(
        translation,
        rotation != null ? QuaternionUtil.Create(rotation) : null,
        scale);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static Matrix4x4 FromTrs(
      Vector3? translation,
      Quaternion? rotation,
      Vector3? scale) {
    var dst = rotation != null
        ? FromRotation(rotation.Value)
        : Matrix4x4.Identity;

    if (translation != null) {
      dst.Translation = translation.Value;
    }

    if (scale != null) {
      dst = Matrix4x4.Multiply(Matrix4x4.CreateScale(scale.Value), dst);
    }

    return dst;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static Matrix4x4 FromCtrs(
      Vector3? center,
      Vector3? translation,
      Quaternion? rotation,
      Vector3? scale) {
    var dst = Matrix4x4.Identity;

    if (translation != null) {
      dst = Matrix4x4.Multiply(FromTranslation(translation.Value), dst);
    }

    if (center != null) {
      dst = Matrix4x4.Multiply(FromTranslation(center.Value), dst);
    }

    if (rotation != null) {
      dst = Matrix4x4.Multiply(FromRotation(rotation.Value), dst);
    }

    if (scale != null) {
      dst = Matrix4x4.Multiply(FromScale(scale.Value), dst);
    }

    if (center != null) {
      dst = Matrix4x4.Multiply(FromTranslation(-center.Value), dst);
    }

    return dst;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static Matrix4x4 AssertInvert(this in Matrix4x4 matrix) {
    Asserts.True(Matrix4x4.Invert(matrix, out var inverted) ||
                 !FinMatrix4x4.STRICT_INVERTING,
                 "Failed to invert matrix!");
    return inverted;
  }

  private static float RescaleBasisRow_(ref float m0,
                                        ref float m1,
                                        ref float m2) {
    var len = new Vector3(m0, m1, m2).Length();
    if (len is > 0f and (< 1e-2f or > 1e2f)) {
      m0 /= len;
      m1 /= len;
      m2 /= len;
      return len;
    }

    return 1f;
  }

  public static void AssertDecompose(this in Matrix4x4 matrix,
                                     out Vector3 translation,
                                     out Quaternion quaternion,
                                     out Vector3 scale) {
    // Matrix4x4.Decompose uses an internal ~1e-4 threshold below which valid
    // tiny basis vectors are replaced with cross products and flip sign (180 deg).
    var matrixToDecompose = matrix;
    var s0 = RescaleBasisRow_(ref matrixToDecompose.M11,
                              ref matrixToDecompose.M12,
                              ref matrixToDecompose.M13);
    var s1 = RescaleBasisRow_(ref matrixToDecompose.M21,
                              ref matrixToDecompose.M22,
                              ref matrixToDecompose.M23);
    var s2 = RescaleBasisRow_(ref matrixToDecompose.M31,
                              ref matrixToDecompose.M32,
                              ref matrixToDecompose.M33);

    Asserts.True(Matrix4x4.Decompose(matrixToDecompose,
                                     out scale,
                                     out quaternion,
                                     out translation) ||
                 !FinMatrix4x4.STRICT_DECOMPOSITION,
                 "Failed to decompose matrix!");
    scale *= new Vector3(s0, s1, s2);
  }

  public static Matrix4x4 FilterTrs(this in Matrix4x4 matrix,
                                    bool keepTranslation,
                                    bool keepRotation,
                                    bool keepScale) {
    matrix.AssertDecompose(out var translation,
                           out var rotation,
                           out var scale);
    return FromTrs(keepTranslation ? translation : null,
                   keepRotation ? rotation : null,
                   keepScale ? scale : null);
  }
}