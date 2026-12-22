using System;

namespace grezzo.schema.cmb;

public static class GrezzoHashUtil {
  /// <summary>
  ///   Computes Grezzo's string hash used in CMB v10+ (Majora's Mask 3D,
  ///   Ever Oasis, Luigi's Mansion 3D) for bone, material, and mesh name
  ///   lookup tables (verified in LM3D/MM3D code.bin).
  /// </summary>
  public static uint HashName(ReadOnlySpan<char> name) {
    var h = (uint) name.Length;
    var step = (name.Length >> 5) | 1;
    for (var i = 0; i <= name.Length; i += step) {
      var ch = i < name.Length ? (byte) name[i] : (byte) 0;
      h ^= (h << 5) + (h >> 2) + ch;
    }

    return h;
  }
}

