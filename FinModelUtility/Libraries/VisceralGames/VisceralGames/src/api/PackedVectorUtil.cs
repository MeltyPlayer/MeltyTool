using System.Numerics;

using fin.math;

namespace visceral.api;

public static class PackedVectorUtil {
  public static Vector3
      ExtractNormalFromUInt32(uint value) {
    var bitsPerAxis = 10;
    var divisor = 512f;
    Vector3 vec = default;
    for (var i = 0; i < 3; ++i) {
      var axisValue = value.ExtractFromRight(bitsPerAxis * i, bitsPerAxis);
      vec[i] = GetSignedValue(axisValue, bitsPerAxis);
    }

    return vec / divisor;
  }

  public static Vector4 ExtractTangentFromUInt32(uint value)
    => new(ExtractNormalFromUInt32(value), 1);

  public static Vector3 ExtractUNorm8x4NormalFromUInt32(uint value)
    => ExtractUNorm8x3_(value);

  public static Vector4 ExtractUNorm8x4TangentFromUInt32(uint value)
    => new(ExtractUNorm8x3_(value), ((value >> 24) & 0xFF) >= 128 ? 1f : -1f);

  private static Vector3 ExtractUNorm8x3_(uint value)
    => new((value & 0xFF) / 127.5f - 1f,
           ((value >> 8) & 0xFF) / 127.5f - 1f,
           ((value >> 16) & 0xFF) / 127.5f - 1f);

  public static int GetSignedValue(uint x, int bitsPerAxis) {
    var isSigned = x.GetBit(bitsPerAxis - 1);
    var mask = BitLogic.GetMask(bitsPerAxis - 1);

    var value = (int) (x & mask);

    if (!isSigned) {
      return value;
    }

    return (int) (-Math.Pow(2, bitsPerAxis - 1) + value);
  }
}