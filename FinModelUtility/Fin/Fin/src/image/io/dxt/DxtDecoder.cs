using System;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;
using System.Threading.Tasks;

using fin.image.formats;

using SixLabors.ImageSharp.PixelFormats;

namespace fin.image.io.dxt;

/// <summary>
///   Fast SIMD/parallel decoders for standard PC S3TC (DXT1, DXT3, DXT5)
///   and BGRA/RGBA channel swizzling.
/// </summary>
public static unsafe class DxtDecoder {
  private static readonly ulong[] ALPHA4_PAIR_LUT_ = BuildAlpha4PairLut_();
  private static readonly Vector128<byte> BGRA_TO_RGBA_MASK_ = Vector128.Create(
      (byte) 2, 1, 0, 3,
      6, 5, 4, 7,
      10, 9, 8, 11,
      14, 13, 12, 15);
  private static readonly Vector128<uint> RGB_CHANNEL_MASK_ =
      Vector128.Create(0x00FFFFFFu);

  private static ulong[] BuildAlpha4PairLut_() {
    var lut = new ulong[256];
    for (var b = 0; b < 256; ++b) {
      var lo = (uint) (b & 0x0F);
      var hi = (uint) (b >> 4);
      var a0 = (lo << 4) | lo;
      var a1 = (hi << 4) | hi;
      lut[b] = ((ulong) a0 << 24) | ((ulong) a1 << 56);
    }

    return lut;
  }

  public static Rgba32Image Decode(
      PixelFormat pixelFormat,
      ReadOnlySpan<byte> src,
      int width,
      int height)
    => pixelFormat switch {
        PixelFormat.DXT1  => DecodeDxt1(src, width, height, false),
        PixelFormat.DXT1A => DecodeDxt1(src, width, height, true),
        PixelFormat.DXT3  => DecodeDxt3(src, width, height),
        PixelFormat.DXT5  => DecodeDxt5(src, width, height),
        _ => throw new ArgumentOutOfRangeException(
            nameof(pixelFormat),
            pixelFormat,
            null),
    };

  public static Rgba32Image DecodeDxt1(
      ReadOnlySpan<byte> src,
      int width,
      int height,
      bool hasAlpha) {
    var format = hasAlpha ? PixelFormat.DXT1A : PixelFormat.DXT1;
    var image = new Rgba32Image(format, width, height);
    DecodeDxt1Into(src, image, width, height, hasAlpha);
    return image;
  }

  public static void DecodeDxt1Into(
      ReadOnlySpan<byte> src,
      Rgba32Image dstImage,
      int width,
      int height,
      bool hasAlpha) {
    using var imageLock = dstImage.UnsafeLock();
    var dstBase = (uint*) imageLock.pixelScan0;

    var bxCount = (width + 3) >> 2;
    var byCount = (height + 3) >> 2;
    var exactFit = (width & 3) == 0 && (height & 3) == 0;

    fixed (byte* srcBase = src)
    fixed (uint* lutPtr = DxtTables.S3TC_RGB565_TO_RGBA32)
    fixed (Vector128<byte>* maskPtr = DxtTables.UNFLIPPED_ROW_MASKS) {
      var sBase = srcBase;
      var lPtr = lutPtr;
      var mPtr = maskPtr;

      if (width * height >= 65536) {
        Parallel.For(
            0,
            byCount,
            by => DecodeDxt1Row_(
                sBase + by * bxCount * 8,
                dstBase,
                lPtr,
                mPtr,
                by,
                bxCount,
                width,
                height,
                exactFit,
                hasAlpha));
      } else {
        for (var by = 0; by < byCount; ++by) {
          DecodeDxt1Row_(
              sBase + by * bxCount * 8,
              dstBase,
              lPtr,
              mPtr,
              by,
              bxCount,
              width,
              height,
              exactFit,
              hasAlpha);
        }
      }
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveOptimization)]
  private static void DecodeDxt1Row_(
      byte* rowSrc,
      uint* scan0,
      uint* rgb565Lut,
      Vector128<byte>* rowMasks,
      int by,
      int bxCount,
      int width,
      int height,
      bool exactFit,
      bool hasAlpha) {
    var imageY = by << 2;
    for (var bx = 0; bx < bxCount; ++bx) {
      var imageX = bx << 2;
      var block = *(ulong*) rowSrc;
      rowSrc += 8;

      var c0 = (ushort) block;
      var c1 = (ushort) (block >> 16);
      var palette = DxtTables.ComputeS3tcPalette(
          c0,
          c1,
          rgb565Lut,
          false,
          hasAlpha);
      var indices = (uint) (block >> 32);

      if (exactFit || (imageX + 4 <= width && imageY + 4 <= height)) {
        DxtTables.Write4x4Block(
            palette,
            rowMasks,
            indices,
            scan0 + imageY * width + imageX,
            width);
      } else {
        Dxt1TileReader.DecodeSubblockClipped(
            palette,
            indices,
            scan0,
            imageX,
            imageY,
            4,
            width,
            height,
            false);
      }
    }
  }

  public static Rgba32Image DecodeDxt3(
      ReadOnlySpan<byte> src,
      int width,
      int height) {
    var image = new Rgba32Image(PixelFormat.DXT3, width, height);
    using var imageLock = image.UnsafeLock();
    var dstBase = (uint*) imageLock.pixelScan0;

    var bxCount = (width + 3) >> 2;
    var byCount = (height + 3) >> 2;
    var exactFit = (width & 3) == 0 && (height & 3) == 0;

    fixed (byte* srcBase = src)
    fixed (uint* lutPtr = DxtTables.S3TC_RGB565_TO_RGBA32)
    fixed (Vector128<byte>* maskPtr = DxtTables.UNFLIPPED_ROW_MASKS)
    fixed (ulong* alphaPairLut = ALPHA4_PAIR_LUT_) {
      var sBase = srcBase;
      var lPtr = lutPtr;
      var mPtr = maskPtr;
      var aLut = alphaPairLut;

      if (width * height >= 65536) {
        Parallel.For(
            0,
            byCount,
            by => DecodeDxt3Row_(
                sBase + by * bxCount * 16,
                dstBase,
                lPtr,
                mPtr,
                aLut,
                by,
                bxCount,
                width,
                height,
                exactFit));
      } else {
        for (var by = 0; by < byCount; ++by) {
          DecodeDxt3Row_(
              sBase + by * bxCount * 16,
              dstBase,
              lPtr,
              mPtr,
              aLut,
              by,
              bxCount,
              width,
              height,
              exactFit);
        }
      }
    }

    return image;
  }

  [MethodImpl(MethodImplOptions.AggressiveOptimization)]
  private static void DecodeDxt3Row_(
      byte* rowSrc,
      uint* scan0,
      uint* rgb565Lut,
      Vector128<byte>* rowMasks,
      ulong* alphaPairLut,
      int by,
      int bxCount,
      int width,
      int height,
      bool exactFit) {
    var imageY = by << 2;
    var rgbMask = RGB_CHANNEL_MASK_;
    for (var bx = 0; bx < bxCount; ++bx) {
      var imageX = bx << 2;
      var alphaBits = *(ulong*) rowSrc;
      var colorBlock = *(ulong*) (rowSrc + 8);
      rowSrc += 16;

      var c0 = (ushort) colorBlock;
      var c1 = (ushort) (colorBlock >> 16);
      var rgbPalette = DxtTables.ComputeS3tcPalette(
                           c0,
                           c1,
                           rgb565Lut,
                           true,
                           false) &
                       rgbMask.AsByte();
      var indices = (uint) (colorBlock >> 32);

      if (exactFit || (imageX + 4 <= width && imageY + 4 <= height)) {
        var dst = scan0 + imageY * width + imageX;
        for (var py = 0; py < 4; ++py) {
          var alphaVec = Vector128.Create(
              alphaPairLut[(alphaBits >> (py * 16)) & 0xFF],
              alphaPairLut[(alphaBits >> (py * 16 + 8)) & 0xFF]).AsByte();
          var rgbVec = Vector128.Shuffle(
              rgbPalette,
              rowMasks[(indices >> (py * 8)) & 0xFF]);
          *(Vector128<byte>*) (dst + py * width) = rgbVec | alphaVec;
        }
      } else {
        var rgbU = rgbPalette.AsUInt32();
        for (var py = 0; py < 4 && imageY + py < height; ++py) {
          var rowAlpha = (ushort) (alphaBits >> (py * 16));
          var rowIdx = (byte) (indices >> (py * 8));
          var dst = scan0 + (imageY + py) * width + imageX;
          for (var px = 0; px < 4 && imageX + px < width; ++px) {
            var a4 = (uint) ((rowAlpha >> (px * 4)) & 0x0F);
            var a = ((a4 << 4) | a4) << 24;
            var c = rgbU.GetElement((rowIdx >> (px * 2)) & 0b11);
            dst[px] = c | a;
          }
        }
      }
    }
  }

  public static Rgba32Image DecodeDxt5(
      ReadOnlySpan<byte> src,
      int width,
      int height) {
    var image = new Rgba32Image(PixelFormat.DXT5, width, height);
    using var imageLock = image.UnsafeLock();
    var dstBase = (uint*) imageLock.pixelScan0;

    var bxCount = (width + 3) >> 2;
    var byCount = (height + 3) >> 2;
    var exactFit = (width & 3) == 0 && (height & 3) == 0;

    fixed (byte* srcBase = src)
    fixed (uint* lutPtr = DxtTables.S3TC_RGB565_TO_RGBA32)
    fixed (Vector128<byte>* maskPtr = DxtTables.UNFLIPPED_ROW_MASKS) {
      var sBase = srcBase;
      var lPtr = lutPtr;
      var mPtr = maskPtr;

      if (width * height >= 65536) {
        Parallel.For(
            0,
            byCount,
            by => DecodeDxt5Row_(
                sBase + by * bxCount * 16,
                dstBase,
                lPtr,
                mPtr,
                by,
                bxCount,
                width,
                height,
                exactFit));
      } else {
        for (var by = 0; by < byCount; ++by) {
          DecodeDxt5Row_(
              sBase + by * bxCount * 16,
              dstBase,
              lPtr,
              mPtr,
              by,
              bxCount,
              width,
              height,
              exactFit);
        }
      }
    }

    return image;
  }

  [MethodImpl(MethodImplOptions.AggressiveOptimization)]
  private static void DecodeDxt5Row_(
      byte* rowSrc,
      uint* scan0,
      uint* rgb565Lut,
      Vector128<byte>* rowMasks,
      int by,
      int bxCount,
      int width,
      int height,
      bool exactFit) {
    var imageY = by << 2;
    var rgbMask = RGB_CHANNEL_MASK_;
    var alphaLut = stackalloc uint[8];

    for (var bx = 0; bx < bxCount; ++bx) {
      var imageX = bx << 2;
      var alphaBlock = *(ulong*) rowSrc;
      var colorBlock = *(ulong*) (rowSrc + 8);
      rowSrc += 16;

      var a0 = (uint) (alphaBlock & 0xFF);
      var a1 = (uint) ((alphaBlock >> 8) & 0xFF);
      alphaLut[0] = a0 << 24;
      alphaLut[1] = a1 << 24;
      if (a0 > a1) {
        alphaLut[2] = (((6 * a0 + 1 * a1 + 3) / 7) << 24);
        alphaLut[3] = (((5 * a0 + 2 * a1 + 3) / 7) << 24);
        alphaLut[4] = (((4 * a0 + 3 * a1 + 3) / 7) << 24);
        alphaLut[5] = (((3 * a0 + 4 * a1 + 3) / 7) << 24);
        alphaLut[6] = (((2 * a0 + 5 * a1 + 3) / 7) << 24);
        alphaLut[7] = (((1 * a0 + 6 * a1 + 3) / 7) << 24);
      } else {
        alphaLut[2] = (((4 * a0 + 1 * a1 + 2) / 5) << 24);
        alphaLut[3] = (((3 * a0 + 2 * a1 + 2) / 5) << 24);
        alphaLut[4] = (((2 * a0 + 3 * a1 + 2) / 5) << 24);
        alphaLut[5] = (((1 * a0 + 4 * a1 + 2) / 5) << 24);
        alphaLut[6] = 0u;
        alphaLut[7] = 0xFF000000u;
      }

      var alphaIdxBits = alphaBlock >> 16;
      var c0 = (ushort) colorBlock;
      var c1 = (ushort) (colorBlock >> 16);
      var rgbPalette = DxtTables.ComputeS3tcPalette(
                           c0,
                           c1,
                           rgb565Lut,
                           true,
                           false) &
                       rgbMask.AsByte();
      var indices = (uint) (colorBlock >> 32);

      if (exactFit || (imageX + 4 <= width && imageY + 4 <= height)) {
        var dst = scan0 + imageY * width + imageX;
        for (var py = 0; py < 4; ++py) {
          var rowAlphaIdx = (uint) (alphaIdxBits >> (py * 12));
          var alphaVec = Vector128.Create(
              alphaLut[rowAlphaIdx & 7],
              alphaLut[(rowAlphaIdx >> 3) & 7],
              alphaLut[(rowAlphaIdx >> 6) & 7],
              alphaLut[(rowAlphaIdx >> 9) & 7]).AsByte();
          var rgbVec = Vector128.Shuffle(
              rgbPalette,
              rowMasks[(indices >> (py * 8)) & 0xFF]);
          *(Vector128<byte>*) (dst + py * width) = rgbVec | alphaVec;
        }
      } else {
        var rgbU = rgbPalette.AsUInt32();
        for (var py = 0; py < 4 && imageY + py < height; ++py) {
          var rowAlphaIdx = (uint) (alphaIdxBits >> (py * 12));
          var rowIdx = (byte) (indices >> (py * 8));
          var dst = scan0 + (imageY + py) * width + imageX;
          for (var px = 0; px < 4 && imageX + px < width; ++px) {
            var a = alphaLut[(rowAlphaIdx >> (px * 3)) & 7];
            var c = rgbU.GetElement((rowIdx >> (px * 2)) & 0b11);
            dst[px] = c | a;
          }
        }
      }
    }
  }

  /// <summary>
  ///   Vectorized BGRA32 -> RGBA32 copy for uncompressed Pfim DDS fallback.
  /// </summary>
  public static void BgraToRgba(byte* src, byte* dst, int pixelCount) {
    var byteCount = pixelCount * 4;
    var i = 0;
    if (Vector128.IsHardwareAccelerated) {
      var mask = BGRA_TO_RGBA_MASK_;
      var simdEnd = byteCount - 16;
      for (; i <= simdEnd; i += 16) {
        var v = Vector128.Load(src + i);
        Vector128.Shuffle(v, mask).Store(dst + i);
      }
    }

    for (; i < byteCount; i += 4) {
      dst[i + 0] = src[i + 2];
      dst[i + 1] = src[i + 1];
      dst[i + 2] = src[i + 0];
      dst[i + 3] = src[i + 3];
    }
  }
}

