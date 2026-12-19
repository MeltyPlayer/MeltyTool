using System;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;

using fin.color;

namespace fin.image.io.dxt;

internal static unsafe class DxtTables {
  public static readonly uint[] CMPR_RGB565_TO_RGBA32 = BuildRgb565Lut_(false);
  public static readonly uint[] S3TC_RGB565_TO_RGBA32 = BuildRgb565Lut_(true);

  public static readonly Vector128<byte>[] UNFLIPPED_ROW_MASKS = BuildRowMasks_(false);
  public static readonly Vector128<byte>[] FLIPPED_ROW_MASKS = BuildRowMasks_(true);

  private static uint[] BuildRgb565Lut_(bool expandGreen) {
    var lut = new uint[65536];
    for (var c = 0; c < 65536; ++c) {
      ColorUtil.SplitRgb565((ushort) c, out var r, out var g, out var b);
      if (expandGreen) {
        g |= (byte) ((c >> 9) & 0x03);
      }

      lut[c] = r | ((uint) g << 8) | ((uint) b << 16) | 0xFF000000u;
    }

    return lut;
  }

  private static Vector128<byte>[] BuildRowMasks_(bool flipBlocksHorizontally) {
    var masks = new Vector128<byte>[256];
    Span<byte> m = stackalloc byte[16];
    for (var b = 0; b < 256; ++b) {
      for (var i = 0; i < 4; ++i) {
        var shift = flipBlocksHorizontally ? (3 - i) * 2 : i * 2;
        var idx = (b >> shift) & 0b11;
        var baseByte = (byte) (idx * 4);
        m[i * 4 + 0] = (byte) (baseByte + 0);
        m[i * 4 + 1] = (byte) (baseByte + 1);
        m[i * 4 + 2] = (byte) (baseByte + 2);
        m[i * 4 + 3] = (byte) (baseByte + 3);
      }

      masks[b] = Vector128.Create<byte>(m);
    }

    return masks;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static Vector128<byte> ComputeCmprPalette(
      ushort c0,
      ushort c1,
      uint* rgb565Lut) {
    var p0 = rgb565Lut[c0];
    var p1 = rgb565Lut[c1];

    var rgb1 = (p0 & 0xFFUL) |
               (((ulong) (p0 >> 8) & 0xFFUL) << 16) |
               (((ulong) (p0 >> 16) & 0xFFUL) << 32);
    var rgb2 = (p1 & 0xFFUL) |
               (((ulong) (p1 >> 8) & 0xFFUL) << 16) |
               (((ulong) (p1 >> 16) & 0xFFUL) << 32);

    uint p2, p3;
    if (c0 > c1) {
      // Exact 3/8 + 5/8 S3TC blend used by GameCube GX CMPR across 16-bit RGB lanes.
      var p2Rgb = ((3 * rgb2 + 5 * rgb1) >> 3) & 0x00FF_00FF_00FFUL;
      var p3Rgb = ((3 * rgb1 + 5 * rgb2) >> 3) & 0x00FF_00FF_00FFUL;
      p2 = PackRgb_(p2Rgb, 0xFF000000u);
      p3 = PackRgb_(p3Rgb, 0xFF000000u);
    } else {
      var p2Rgb = ((rgb1 + rgb2) >> 1) & 0x00FF_00FF_00FFUL;
      var base2 = PackRgb_(p2Rgb, 0u);
      p2 = base2 | 0xFF000000u;
      // Transparent CMPR texels retain palette[2]'s RGB with A=0 for GX shaders.
      p3 = base2;
    }

    return Vector128.Create(p0, p1, p2, p3).AsByte();
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static Vector128<byte> ComputeS3tcPalette(
      ushort c0,
      ushort c1,
      uint* rgb565Lut,
      bool always4Color,
      bool alphaZeroOnTransparent) {
    var p0 = rgb565Lut[c0];
    var p1 = rgb565Lut[c1];

    var r0 = p0 & 0xFFu;
    var g0 = (p0 >> 8) & 0xFFu;
    var b0 = (p0 >> 16) & 0xFFu;
    var r1 = p1 & 0xFFu;
    var g1 = (p1 >> 8) & 0xFFu;
    var b1 = (p1 >> 16) & 0xFFu;

    uint p2, p3;
    if (always4Color || c0 > c1) {
      var r2 = ((2 * r0 + r1) * 43691u) >> 17;
      var g2 = ((2 * g0 + g1) * 43691u) >> 17;
      var b2 = ((2 * b0 + b1) * 43691u) >> 17;
      var r3 = ((r0 + 2 * r1) * 43691u) >> 17;
      var g3 = ((g0 + 2 * g1) * 43691u) >> 17;
      var b3 = ((b0 + 2 * b1) * 43691u) >> 17;
      p2 = r2 | (g2 << 8) | (b2 << 16) | 0xFF000000u;
      p3 = r3 | (g3 << 8) | (b3 << 16) | 0xFF000000u;
    } else {
      var r2 = (r0 + r1) >> 1;
      var g2 = (g0 + g1) >> 1;
      var b2 = (b0 + b1) >> 1;
      p2 = r2 | (g2 << 8) | (b2 << 16) | 0xFF000000u;
      p3 = alphaZeroOnTransparent ? 0u : 0xFF000000u;
    }

    return Vector128.Create(p0, p1, p2, p3).AsByte();
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void Write4x4Block(
      Vector128<byte> palette,
      Vector128<byte>* rowMasks,
      uint indices,
      uint* dst,
      int stride) {
    *(Vector128<byte>*) dst =
        Vector128.Shuffle(palette, rowMasks[indices & 0xFF]);
    *(Vector128<byte>*) (dst + stride) =
        Vector128.Shuffle(palette, rowMasks[(indices >> 8) & 0xFF]);
    *(Vector128<byte>*) (dst + 2 * stride) =
        Vector128.Shuffle(palette, rowMasks[(indices >> 16) & 0xFF]);
    *(Vector128<byte>*) (dst + 3 * stride) =
        Vector128.Shuffle(palette, rowMasks[indices >> 24]);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static uint PackRgb_(ulong rgb64, uint alphaMask)
    => (uint) ((rgb64 & 0xFFUL) |
               ((rgb64 >> 8) & 0xFF00UL) |
               ((rgb64 >> 16) & 0xFF0000UL)) |
       alphaMask;
}
