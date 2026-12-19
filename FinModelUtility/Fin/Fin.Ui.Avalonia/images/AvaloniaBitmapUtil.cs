using System;
using System.Collections.Concurrent;

using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

using fin.image;
using fin.image.formats;
using fin.model;

using SixLabors.ImageSharp.PixelFormats;

using PixelFormat = Avalonia.Platform.PixelFormat;

namespace fin.ui.avalonia.images;

public static class AvaloniaBitmapUtil {
  private static readonly ConcurrentDictionary<IReadOnlyImage, Bitmap>
      imageCache_ = new();

  private static readonly ConcurrentDictionary<IReadOnlyTexture, Bitmap>
      mergedMipmapCache_ = new();

  public static void ClearCache() {
    foreach (var bitmap in imageCache_.Values) {
      bitmap.Dispose();
    }

    imageCache_.Clear();

    foreach (var bitmap in mergedMipmapCache_.Values) {
      bitmap.Dispose();
    }

    mergedMipmapCache_.Clear();
  }

  public static Bitmap AsAvaloniaImage(this IReadOnlyTexture texture)
    => AsAvaloniaImage(texture.Image);

  public static unsafe Bitmap AsAvaloniaImage(this IReadOnlyImage image) {
    if (imageCache_.TryGetValue(image, out var bitmap)) {
      return bitmap;
    }

    var pixelSize = new PixelSize(image.Width, image.Height);
    var dpi = new Vector(96, 96);
    var stride = 4 * image.Width;

    switch (image) {
      case DxtCompressedImage dxtImage: {
        bitmap = dxtImage.AsRgba32Image().AsAvaloniaImage();
        break;
      }
      case Rgba32Image rgba32Image: {
        using var fastLock = rgba32Image.Lock();
        fixed (Rgba32* ptr = &fastLock.Pixels.GetPinnableReference()) {
          bitmap = new Bitmap(PixelFormat.Rgba8888,
                              AlphaFormat.Unpremul,
                              new IntPtr(ptr),
                              pixelSize,
                              dpi,
                              stride);
        }

        break;
      }
      default: {
        var data = new Rgba32[image.Width * image.Height];
        BlitFinImageIntoArray_(image, data, 0, 0, image.Width);

        fixed (Rgba32* ptr = data) {
          bitmap = new Bitmap(PixelFormat.Rgba8888,
                              AlphaFormat.Unpremul,
                              new IntPtr(ptr),
                              pixelSize,
                              dpi,
                              stride);
        }

        break;
      }
    }

    return imageCache_[image] = bitmap;
  }

  public static unsafe Bitmap AsMergedMipmapAvaloniaImage(
      this IReadOnlyTexture texture) {
    var mipmapImages = texture.MipmapImages;
    if (mipmapImages.Length == 1) {
      return texture.AsAvaloniaImage();
    }

    if (mergedMipmapCache_.TryGetValue(texture, out var cachedBitmap)) {
      return cachedBitmap;
    }

    var firstImage = texture.Image;
    var pixelSize = new PixelSize((int) (firstImage.Width * 1.5f),
                                  firstImage.Height);
    var dpi = new Vector(96, 96);
    var stride = 4 * pixelSize.Width;
    var data = new Rgba32[pixelSize.Width * pixelSize.Height];

    var baseDstY = 0;
    for (var i = 0; i < mipmapImages.Length; i++) {
      var baseDstX = i == 0 ? 0 : firstImage.Width;

      var mipmapImage = mipmapImages[i];
      BlitFinImageIntoArray_(mipmapImage, data, baseDstX, baseDstY, pixelSize.Width);

      if (i >= 1) {
        baseDstY += mipmapImage.Height;
      }
    }

    fixed (Rgba32* ptr = data) {
      return mergedMipmapCache_[texture] = new Bitmap(
          PixelFormat.Rgba8888,
          AlphaFormat.Premul,
          new IntPtr(ptr),
          pixelSize,
          dpi,
          stride);
    }
  }

  private static void BlitFinImageIntoArray_(IReadOnlyImage src,
                                             Memory<Rgba32> dstMemory,
                                             int baseDstX,
                                             int baseDstY,
                                             int dstStride) {
    var width = src.Width;
    var height = src.Height;

    switch (src) {
      case DxtCompressedImage dxtImage: {
        BlitFinImageIntoArray_(
            dxtImage.AsRgba32Image(),
            dstMemory,
            baseDstX,
            baseDstY,
            dstStride);
        return;
      }
      case Rgba32Image rgba32Image: {
        var dstSpan = dstMemory.Span;
        var dstX = baseDstX;

        using var fastLock = rgba32Image.Lock();
        var srcSpan = fastLock.Pixels;
        for (var y = 0; y < height; ++y) {
          var dstY = baseDstY + y;
          var dstRowSpan = dstSpan.Slice(dstY * dstStride + dstX, width);
          srcSpan.Slice(y * width, width).CopyTo(dstRowSpan);
        }

        break;
      }
      case I8Image i8Image: {
        BlitLockedImage_<L8, I8ToRgba32Converter>(
            i8Image,
            dstMemory,
            baseDstX,
            baseDstY,
            dstStride);
        break;
      }
      case L8Image l8Image: {
        BlitLockedImage_<L8, L8ToRgba32Converter>(
            l8Image,
            dstMemory,
            baseDstX,
            baseDstY,
            dstStride);
        break;
      }
      case La16Image la16Image: {
        BlitLockedImage_<La16, La16ToRgba32Converter>(
            la16Image,
            dstMemory,
            baseDstX,
            baseDstY,
            dstStride);
        break;
      }
      case Rgb24Image rgb24Image: {
        BlitLockedImage_<Rgb24, Rgb24ToRgba32Converter>(
            rgb24Image,
            dstMemory,
            baseDstX,
            baseDstY,
            dstStride);
        break;
      }
      default: {
        src.Access(get => {
          var dstSpan = dstMemory.Span;
          for (var y = 0; y < height; ++y) {
            for (var x = 0; x < width; ++x) {
              get(x, y, out var r, out var g, out var b, out var a);

              var dstX = baseDstX + x;
              var dstY = baseDstY + y;
              dstSpan[dstY * dstStride + dstX] = new Rgba32(r, g, b, a);
            }
          }
        });
        break;
      }
    }
  }

  private interface IPixelToRgba32Converter<in TPixel> {
    static abstract Rgba32 Convert(TPixel pixel);
  }

  private readonly struct I8ToRgba32Converter : IPixelToRgba32Converter<L8> {
    public static Rgba32 Convert(L8 p)
      => new(p.PackedValue, p.PackedValue, p.PackedValue, p.PackedValue);
  }

  private readonly struct L8ToRgba32Converter : IPixelToRgba32Converter<L8> {
    public static Rgba32 Convert(L8 p)
      => new(p.PackedValue, p.PackedValue, p.PackedValue, 255);
  }

  private readonly struct La16ToRgba32Converter : IPixelToRgba32Converter<La16> {
    public static Rgba32 Convert(La16 p) => new(p.L, p.L, p.L, p.A);
  }

  private readonly struct Rgb24ToRgba32Converter : IPixelToRgba32Converter<Rgb24> {
    public static Rgba32 Convert(Rgb24 p) => new(p.R, p.G, p.B, 255);
  }

  private static void BlitLockedImage_<TPixel, TConverter>(
      IImage<TPixel> src,
      Memory<Rgba32> dstMemory,
      int baseDstX,
      int baseDstY,
      int dstStride)
      where TPixel : unmanaged, IPixel<TPixel>
      where TConverter : IPixelToRgba32Converter<TPixel> {
    var width = src.Width;
    var height = src.Height;
    var dstSpan = dstMemory.Span;

    using var fastLock = src.Lock();
    var srcSpan = fastLock.Pixels;
    for (var y = 0; y < height; ++y) {
      var srcRow = srcSpan.Slice(y * width, width);
      var dstRow = dstSpan.Slice((baseDstY + y) * dstStride + baseDstX, width);
      for (var x = 0; x < width; ++x) {
        dstRow[x] = TConverter.Convert(srcRow[x]);
      }
    }
  }
}