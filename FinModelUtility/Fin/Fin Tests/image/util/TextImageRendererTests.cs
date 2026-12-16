using NUnit.Framework;

using SixLabors.Fonts;
using SixLabors.ImageSharp;

using Assert = NUnit.Framework.Assert;

namespace fin.image.util;

public sealed class TextImageRendererTests {
  [TestCase("Arimo-Regular.ttf", FontStyle.Regular)]
  [TestCase("Arimo-Bold.ttf", FontStyle.Bold)]
  [TestCase("Arimo-Italic.ttf", FontStyle.Italic)]
  [TestCase("Arimo-BoldItalic.ttf", FontStyle.BoldItalic)]
  [TestCase("Tinos-Regular.ttf", FontStyle.Regular)]
  [TestCase("Tinos-Bold.ttf", FontStyle.Bold)]
  [TestCase("Tinos-Italic.ttf", FontStyle.Italic)]
  [TestCase("Tinos-BoldItalic.ttf", FontStyle.BoldItalic)]
  [TestCase("Cousine-Regular.ttf", FontStyle.Regular)]
  [TestCase("Cousine-Bold.ttf", FontStyle.Bold)]
  [TestCase("Cousine-Italic.ttf", FontStyle.Italic)]
  [TestCase("Cousine-BoldItalic.ttf", FontStyle.BoldItalic)]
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
    var font = TextImageRenderer.CreateEmbeddedFont("Arimo-Regular.ttf", 72f);
    using var image = TextImageRenderer.RenderToImage("", font, Color.White);

    Assert.That(image.Width, Is.EqualTo(1));
    Assert.That(image.Height, Is.EqualTo(1));
  }

  [Test]
  public void TestMultiLineCenterAndRightAlignmentPositionTopLineRelativeToBottomLine() {
    var font = TextImageRenderer.CreateEmbeddedFont("Arimo-Regular.ttf", 72f);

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

  [TestCase("Arimo-Regular.ttf")]
  [TestCase("Tinos-Regular.ttf")]
  [TestCase("Cousine-Regular.ttf")]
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

  [TestCase("Arimo-Regular.ttf")]
  [TestCase("Tinos-Regular.ttf")]
  [TestCase("Cousine-Regular.ttf")]
  public void TestDefaultLineSpacingAdvancesByOneEm(string fontFileName) {
    var font = TextImageRenderer.CreateEmbeddedFont(fontFileName, 72f);

    using var oneLineImg = TextImageRenderer.RenderToImage(
        "HHHH",
        font,
        Color.White,
        out var oneMetrics);
    using var twoLineImg = TextImageRenderer.RenderToImage(
        "HHHH\nHHHH",
        font,
        Color.White,
        out var twoMetrics);

    Assert.That(twoMetrics.FirstLineBaselineY,
                Is.EqualTo(oneMetrics.FirstLineBaselineY).Within(0.01f));
    Assert.That(oneMetrics.FirstLineBaselineY,
                Is.EqualTo(oneLineImg.Height).Within(1f));
    Assert.That(twoLineImg.Height - oneLineImg.Height,
                Is.EqualTo(oneMetrics.PixelsPerEm).Within(2f));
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
