using fin.image.formats;
using fin.util.asserts;

using SixLabors.ImageSharp.PixelFormats;

namespace fin.image.util;

public static class ChannelUtils {
  public static Rgba32Image MergeColorAndAlphaImages(
      IImage colorImage,
      IImage<L8> alphaImage) {
    Asserts.Equal((colorImage.Width, colorImage.Height),
                  (alphaImage.Width, alphaImage.Height));

    var width = colorImage.Width;
    var height = colorImage.Height;

    var mergedImage = new Rgba32Image(PixelFormat.RGB888, width, height);

    colorImage.Access(getColorHandler => {
      using var mergedImageLock = mergedImage.Lock();
      var mergedImageScan0 = mergedImageLock.Pixels;

      using var alphaImageLock = alphaImage.Lock();
      var alphaImageScan0 = alphaImageLock.Bytes;

      for (var y = 0; y < height; ++y) {
        for (var x = 0; x < width; ++x) {
          getColorHandler(x, y, out var r, out var g, out var b, out _);

          var i = y * width + x;
          var a = alphaImageScan0[i];

          mergedImageScan0[i] = new Rgba32(r, g, b, a);
        }
      }
    });

    return mergedImage;
  }
}