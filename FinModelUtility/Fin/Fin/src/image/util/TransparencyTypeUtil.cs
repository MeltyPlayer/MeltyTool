using System;
using System.Runtime.Intrinsics;

using fin.image.formats;
using fin.math.floats;

namespace fin.image.util;

public enum TransparencyType {
  OPAQUE,
  MASK,
  TRANSPARENT,
}

public static class TransparencyTypeUtil {
  public static TransparencyType GetTransparencyType(float value) {
    if (value.IsRoughly1()) {
      return TransparencyType.OPAQUE;
    }

    if (value.IsRoughly0()) {
      return TransparencyType.MASK;
    }

    return TransparencyType.TRANSPARENT;
  }

  public static unsafe TransparencyType GetTransparencyType(IReadOnlyImage image) {
    if (!image.HasAlphaChannel) {
      return TransparencyType.OPAQUE;
    }

    switch (image) {
      case DxtCompressedImage dxtImage: {
        return dxtImage.GetTransparencyType();
      }
      case La16Image la16Image: {
        using var imgLock = la16Image.UnsafeLock();

        var transparencyType = TransparencyType.OPAQUE;
        var scan0 = imgLock.pixelScan0;
        for (var i = 0; i < imgLock.lengthInPixels; ++i) {
          var pixel = scan0[i];
          switch (pixel.A) {
            case 0: {
              transparencyType = TransparencyType.MASK;
              break;
            }
            case < 255: {
              return TransparencyType.TRANSPARENT;
            }
          }
        }

        return transparencyType;
      }
      case Rgba32Image rgba32Image: {
        using var imgLock = rgba32Image.UnsafeLock();
        return GetRgba32TransparencyType_(
            (uint*) imgLock.pixelScan0,
            imgLock.lengthInPixels);
      }
    }

    {
      var transparencyType = TransparencyType.OPAQUE;
      image.Access(
          getHandler => {
            for (var y = 0; y < image.Height; ++y) {
              for (var x = 0; x < image.Width; ++x) {
                getHandler(x, y, out _, out _, out _, out var a);
                switch (a) {
                  case 0: {
                    transparencyType = TransparencyType.MASK;
                    break;
                  }
                  case < 255: {
                    transparencyType = TransparencyType.TRANSPARENT;
                    return;
                  }
                }
              }
            }
          });

      return transparencyType;
    }
  }

  public static unsafe TransparencyType GetDxtTransparencyType(
      PixelFormat pixelFormat,
      ReadOnlySpan<byte> compressedBytes,
      int width,
      int height) {
    if (pixelFormat == PixelFormat.DXT1) {
      return TransparencyType.OPAQUE;
    }

    var bxCount = (width + 3) >> 2;
    var byCount = (height + 3) >> 2;
    var exactFit = (width & 3) == 0 && (height & 3) == 0;
    var totalBlocks = bxCount * byCount;

    fixed (byte* srcBase = compressedBytes) {
      if (pixelFormat == PixelFormat.DXT1A) {
        if (compressedBytes.Length < totalBlocks * 8) {
          return TransparencyType.OPAQUE;
        }

        for (var by = 0; by < byCount; ++by) {
          var rowEndY = exactFit ? 4 : Math.Min(4, height - (by << 2));
          for (var bx = 0; bx < bxCount; ++bx) {
            var block = *(ulong*) (srcBase + (by * bxCount + bx) * 8);
            var c0 = (ushort) block;
            var c1 = (ushort) (block >> 16);
            if (c0 > c1) {
              continue;
            }

            var indices = (uint) (block >> 32);
            if (exactFit || (bx + 1 < bxCount && rowEndY == 4)) {
              // True iff any 2-bit index in indices equals 0b11:
              if (((indices & (indices >> 1)) & 0x55555555u) != 0) {
                return TransparencyType.MASK;
              }
            } else {
              var rowEndX = Math.Min(4, width - (bx << 2));
              for (var py = 0; py < rowEndY; ++py) {
                var rowIdx = (byte) (indices >> (py * 8));
                for (var px = 0; px < rowEndX; ++px) {
                  if (((rowIdx >> (px * 2)) & 0b11) == 0b11) {
                    return TransparencyType.MASK;
                  }
                }
              }
            }
          }
        }

        return TransparencyType.OPAQUE;
      }

      if (pixelFormat == PixelFormat.DXT3) {
        if (compressedBytes.Length < totalBlocks * 16) {
          return TransparencyType.OPAQUE;
        }

        var hasZero = false;
        for (var by = 0; by < byCount; ++by) {
          var rowEndY = exactFit ? 4 : Math.Min(4, height - (by << 2));
          for (var bx = 0; bx < bxCount; ++bx) {
            var alphaBlock = *(ulong*) (srcBase + (by * bxCount + bx) * 16);
            if (alphaBlock == ulong.MaxValue) {
              continue;
            }

            var rowEndX = exactFit ? 4 : Math.Min(4, width - (bx << 2));
            for (var py = 0; py < rowEndY; ++py) {
              var rowAlpha = (ushort) (alphaBlock >> (py * 16));
              for (var px = 0; px < rowEndX; ++px) {
                var a4 = (rowAlpha >> (px * 4)) & 0x0F;
                if (a4 == 0) {
                  hasZero = true;
                } else if (a4 < 15) {
                  return TransparencyType.TRANSPARENT;
                }
              }
            }
          }
        }

        return hasZero ? TransparencyType.MASK : TransparencyType.OPAQUE;
      }

      if (pixelFormat == PixelFormat.DXT5) {
        if (compressedBytes.Length < totalBlocks * 16) {
          return TransparencyType.OPAQUE;
        }

        var hasZero = false;
        var alphaTable = stackalloc byte[8];
        for (var by = 0; by < byCount; ++by) {
          var rowEndY = exactFit ? 4 : Math.Min(4, height - (by << 2));
          for (var bx = 0; bx < bxCount; ++bx) {
            var alphaBlock = *(ulong*) (srcBase + (by * bxCount + bx) * 16);
            var a0 = (byte) (alphaBlock & 0xFF);
            var a1 = (byte) ((alphaBlock >> 8) & 0xFF);
            if (a0 == 255 && a1 == 255) {
              continue;
            }

            if (a0 == 0 && a1 == 0) {
              hasZero = true;
              continue;
            }

            alphaTable[0] = a0;
            alphaTable[1] = a1;
            if (a0 > a1) {
              alphaTable[2] = (byte) ((6 * a0 + 1 * a1 + 3) / 7);
              alphaTable[3] = (byte) ((5 * a0 + 2 * a1 + 3) / 7);
              alphaTable[4] = (byte) ((4 * a0 + 3 * a1 + 3) / 7);
              alphaTable[5] = (byte) ((3 * a0 + 4 * a1 + 3) / 7);
              alphaTable[6] = (byte) ((2 * a0 + 5 * a1 + 3) / 7);
              alphaTable[7] = (byte) ((1 * a0 + 6 * a1 + 3) / 7);
            } else {
              alphaTable[2] = (byte) ((4 * a0 + 1 * a1 + 2) / 5);
              alphaTable[3] = (byte) ((3 * a0 + 2 * a1 + 2) / 5);
              alphaTable[4] = (byte) ((2 * a0 + 3 * a1 + 2) / 5);
              alphaTable[5] = (byte) ((1 * a0 + 4 * a1 + 2) / 5);
              alphaTable[6] = 0;
              alphaTable[7] = 255;
            }

            var idxBits = alphaBlock >> 16;
            var rowEndX = exactFit ? 4 : Math.Min(4, width - (bx << 2));
            for (var py = 0; py < rowEndY; ++py) {
              var rowAlphaIdx = (uint) (idxBits >> (py * 12));
              for (var px = 0; px < rowEndX; ++px) {
                var a = alphaTable[(rowAlphaIdx >> (px * 3)) & 7];
                if (a == 0) {
                  hasZero = true;
                } else if (a < 255) {
                  return TransparencyType.TRANSPARENT;
                }
              }
            }
          }
        }

        return hasZero ? TransparencyType.MASK : TransparencyType.OPAQUE;
      }
    }

    return TransparencyType.OPAQUE;
  }

  private static unsafe TransparencyType GetRgba32TransparencyType_(
      uint* ptr,
      int len) {
    var hasZero = false;
    var i = 0;

    if (Vector256.IsHardwareAccelerated && len >= 8) {
      var allOpaque = Vector256.Create(0xFF000000u);
      var allZero = Vector256<uint>.Zero;
      var simdEnd = len - 8;
      for (; i <= simdEnd; i += 8) {
        var alpha = Vector256.Load(ptr + i) & allOpaque;
        if (alpha == allOpaque) {
          continue;
        }

        var isZeroOrOpaque = Vector256.Equals(alpha, allOpaque) |
                             Vector256.Equals(alpha, allZero);
        if (isZeroOrOpaque != Vector256<uint>.AllBitsSet) {
          return TransparencyType.TRANSPARENT;
        }

        hasZero = true;
      }
    } else if (Vector128.IsHardwareAccelerated && len >= 4) {
      var allOpaque = Vector128.Create(0xFF000000u);
      var allZero = Vector128<uint>.Zero;
      var simdEnd = len - 4;
      for (; i <= simdEnd; i += 4) {
        var alpha = Vector128.Load(ptr + i) & allOpaque;
        if (alpha == allOpaque) {
          continue;
        }

        var isZeroOrOpaque = Vector128.Equals(alpha, allOpaque) |
                             Vector128.Equals(alpha, allZero);
        if (isZeroOrOpaque != Vector128<uint>.AllBitsSet) {
          return TransparencyType.TRANSPARENT;
        }

        hasZero = true;
      }
    }

    for (; i < len; ++i) {
      var a = ptr[i] >> 24;
      if (a == 0) {
        hasZero = true;
      } else if (a < 255) {
        return TransparencyType.TRANSPARENT;
      }
    }

    return hasZero ? TransparencyType.MASK : TransparencyType.OPAQUE;
  }

  public static TransparencyType Merge(this TransparencyType lhs,
                                       TransparencyType rhs) {
    if (lhs == TransparencyType.TRANSPARENT ||
        rhs == TransparencyType.TRANSPARENT) {
      return TransparencyType.TRANSPARENT;
    }

    if (lhs == TransparencyType.MASK ||
        rhs == TransparencyType.MASK) {
      return TransparencyType.MASK;
    }

    return TransparencyType.OPAQUE;
  }
}