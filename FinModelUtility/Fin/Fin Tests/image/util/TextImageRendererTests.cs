using NUnit.Framework;

using SixLabors.Fonts;
using SixLabors.ImageSharp;

using Assert = NUnit.Framework.Assert;

namespace fin.image.util;

public sealed class TextImageRendererTests {
  [TestCase("OpenSans-Regular.ttf", FontStyle.Regular)]
  [TestCase("OpenSans-Bold.ttf", FontStyle.Bold)]
  [TestCase("OpenSans-Italic.ttf", FontStyle.Italic)]
  [TestCase("OpenSans-BoldItalic.ttf", FontStyle.BoldItalic)]
  [TestCase("Merriweather-Regular.ttf", FontStyle.Regular)]
  [TestCase("Merriweather-Bold.ttf", FontStyle.Bold)]
  [TestCase("Merriweather-Italic.ttf", FontStyle.Italic)]
  [TestCase("Merriweather-BoldItalic.ttf", FontStyle.BoldItalic)]
  [TestCase("CourierPrime-Regular.ttf", FontStyle.Regular)]
  [TestCase("CourierPrime-Bold.ttf", FontStyle.Bold)]
  [TestCase("CourierPrime-Italic.ttf", FontStyle.Italic)]
  [TestCase("CourierPrime-BoldItalic.ttf", FontStyle.BoldItalic)]
  public void TestEmbeddedFontsLoadAndRenderNonEmptyAlpha(
      string fontFileName,
      FontStyle style) {
    var font = TextImageRenderer.CreateEmbeddedFont(fontFileName, 72f, style);
    using var image = TextImageRenderer.RenderToImage(
        "Hello\nWorld",
        font,
        Color.White,
        TextHorizontalAlignment.CENTER);

    Assert.That(image.Width, Is.GreaterThan(1));
    Assert.That(image.Height, Is.GreaterThan(1));

    var hasOpaquePixel = false;
    image.Access(getHandler => {
      for (var y = 0; y < image.Height && !hasOpaquePixel; ++y) {
        for (var x = 0; x < image.Width; ++x) {
          getHandler(x, y, out var r, out var g, out var b, out var a);
          if (a > 0) {
            Assert.That(r, Is.EqualTo(255));
            Assert.That(g, Is.EqualTo(255));
            Assert.That(b, Is.EqualTo(255));
            hasOpaquePixel = true;
            break;
          }
        }
      }
    });

    Assert.That(hasOpaquePixel, Is.True);
  }

  [Test]
  public void TestEmptyTextProducesSafeNonZeroImage() {
    var font = TextImageRenderer.CreateEmbeddedFont("OpenSans-Regular.ttf", 72f);
    using var image = TextImageRenderer.RenderToImage("", font, Color.White);

    Assert.That(image.Width, Is.EqualTo(1));
    Assert.That(image.Height, Is.EqualTo(1));
  }

  [Test]
  public void TestMultiLineCenterAndRightAlignmentPositionTopLineRelativeToBottomLine() {
    var font = TextImageRenderer.CreateEmbeddedFont("OpenSans-Regular.ttf", 72f);

    using var centered = TextImageRenderer.RenderToImage(
        "I\nMMMMM",
        font,
        Color.White,
        TextHorizontalAlignment.CENTER);
    using var right = TextImageRenderer.RenderToImage(
        "I\nMMMMM",
        font,
        Color.White,
        TextHorizontalAlignment.RIGHT);

    var centeredFirstLineMinX = FindMinOpaqueXInTopHalf_(centered);
    var rightFirstLineMinX = FindMinOpaqueXInTopHalf_(right);

    Assert.That(centeredFirstLineMinX, Is.GreaterThan(centered.Width / 4));
    Assert.That(centeredFirstLineMinX, Is.LessThan(centered.Width * 3 / 4));
    Assert.That(rightFirstLineMinX, Is.GreaterThan(right.Width * 3 / 4));
  }

  [TestCase("OpenSans-Regular.ttf")]
  [TestCase("Merriweather-Regular.ttf")]
  [TestCase("CourierPrime-Regular.ttf")]
  public void TestFirstLineBaselineMatchesFlatCapBottom(string fontFileName) {
    var font = TextImageRenderer.CreateEmbeddedFont(fontFileName, 72f);

    using var flatImg = TextImageRenderer.RenderToImage(
        "HHHH",
        font,
        Color.White,
        out var flatMetrics);
    using var descImg = TextImageRenderer.RenderToImage(
        "HHpp\nSecond",
        font,
        Color.White,
        out var descMetrics);

    Assert.That(flatMetrics.PixelsPerEm, Is.EqualTo(96f));
    Assert.That(descMetrics.FirstLineBaselineY,
                Is.EqualTo(flatMetrics.FirstLineBaselineY).Within(0.01f));
    Assert.That(flatMetrics.FirstLineBaselineY,
                Is.EqualTo(flatImg.Height).Within(1f));
    Assert.That(descMetrics.Height,
                Is.GreaterThan(flatMetrics.Height * 1.5f));
  }

  private static int FindMinOpaqueXInTopHalf_(IImage image) {
    var minX = int.MaxValue;
    image.Access(getHandler => {
      for (var y = 0; y < image.Height / 2; ++y) {
        for (var x = 0; x < image.Width; ++x) {
          getHandler(x, y, out _, out _, out _, out var a);
          if (a > 0 && x < minX) {
            minX = x;
          }
        }
      }
    });
    return minX;
  }
}
