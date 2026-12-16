using System;
using System.Collections.Concurrent;
using System.IO;
using System.Numerics;
using System.Reflection;

using fin.image.formats;

using SixLabors.Fonts;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Drawing.Processing;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace fin.image.util;

public enum TextHorizontalAlignment {
  LEFT,
  CENTER,
  RIGHT,
}

public readonly record struct TextLayoutMetrics(
    int Width,
    int Height,
    float FirstLineBaselineY,
    float PixelsPerEm);

public static class TextImageRenderer {
  public const float DPI = 96f;

  private static readonly ConcurrentDictionary<string, FontFamily>
      FONT_FAMILIES_BY_RESOURCE_NAME_ = new();

  public static Font CreateEmbeddedFont(
      string fontFileName,
      float size,
      FontStyle style = FontStyle.Regular) {
    var family = FONT_FAMILIES_BY_RESOURCE_NAME_.GetOrAdd(
        fontFileName,
        LoadEmbeddedFontFamily_);
    return family.CreateFont(size, style);
  }

  public static float GetPixelsPerEm(Font font) => font.Size * (DPI / 72f);

  public static float GetFirstLineBaselineY(
      Font font,
      string text,
      TextHorizontalAlignment alignment = TextHorizontalAlignment.LEFT,
      float lineSpacing = 1f) {
    if (string.IsNullOrEmpty(text)) {
      return 0;
    }

    var (_, _, minY, _, _, baselineY)
        = MeasureLayout_(text, font, alignment, lineSpacing);
    return baselineY - minY;
  }

  public static Vector2 Measure(
      string text,
      Font font,
      TextHorizontalAlignment alignment = TextHorizontalAlignment.LEFT,
      float lineSpacing = 1f) {
    if (string.IsNullOrEmpty(text)) {
      return Vector2.Zero;
    }

    var (_, _, _, width, height, _)
        = MeasureLayout_(text, font, alignment, lineSpacing);
    return new Vector2(width, height);
  }

  public static IImage RenderToImage(
      string text,
      Font font,
      SixLabors.ImageSharp.Color color,
      TextHorizontalAlignment alignment = TextHorizontalAlignment.LEFT,
      float lineSpacing = 1f)
    => RenderToImage(text, font, color, out _, alignment, lineSpacing);

  public static IImage RenderToImage(
      string text,
      Font font,
      SixLabors.ImageSharp.Color color,
      out TextLayoutMetrics metrics,
      TextHorizontalAlignment alignment = TextHorizontalAlignment.LEFT,
      float lineSpacing = 1f) {
    var pixelsPerEm = GetPixelsPerEm(font);
    if (string.IsNullOrWhiteSpace(text)) {
      metrics = new TextLayoutMetrics(1, 1, 0, pixelsPerEm);
      return new Rgba32Image(PixelFormat.RGBA8888, 1, 1);
    }

    var (_, minX, minY, width, height, baselineY)
        = MeasureLayout_(text, font, alignment, lineSpacing);

    var drawOptions = CreateOptions_(
        font,
        alignment,
        new PointF(-minX, -minY),
        lineSpacing);

    var image = new Image<Rgba32>(width, height);
    image.Mutate(ctx => ctx.DrawText(drawOptions, text, color));
    metrics = new TextLayoutMetrics(width,
                                    height,
                                    baselineY - minY,
                                    pixelsPerEm);
    return new Rgba32Image(PixelFormat.RGBA8888, image);
  }

  private static (FontRectangle Bounds, float MinX, float MinY, int Width,
      int Height, float BaselineY)
      MeasureLayout_(
          string text,
          Font font,
          TextHorizontalAlignment alignment,
          float lineSpacing) {
    var options = CreateOptions_(font, alignment, PointF.Empty, lineSpacing);
    var bounds = TextMeasurer.MeasureBounds(text, options);
    var minX = MathF.Floor(bounds.Left);
    var minY = MathF.Floor(bounds.Top);
    var width = Math.Max(1, (int) (MathF.Ceiling(bounds.Right) - minX));
    var height = Math.Max(1, (int) (MathF.Ceiling(bounds.Bottom) - minY));

    var fontMetrics = font.FontMetrics;
    var horizontalMetrics = fontMetrics.HorizontalMetrics;
    var pixelsPerEm = GetPixelsPerEm(font);
    // With VerticalAlignment.Top at Origin = (0, 0), SixLabors.Fonts places
    // line 0's baseline at Ascender - (LineHeight - UnitsPerEm) / 2 in font units,
    // shifted vertically by pixelsPerEm * (lineSpacing - 1) / 2.
    var baselineFontUnits =
        horizontalMetrics.Ascender -
        (horizontalMetrics.LineHeight - fontMetrics.UnitsPerEm) * 0.5f;
    var baselineY = baselineFontUnits * pixelsPerEm / fontMetrics.UnitsPerEm +
                    pixelsPerEm * 0.5f * (lineSpacing - 1f);

    return (bounds, minX, minY, width, height, baselineY);
  }

  private static RichTextOptions CreateOptions_(
      Font font,
      TextHorizontalAlignment alignment,
      PointF origin,
      float lineSpacing)
    => new(font) {
        Dpi = DPI,
        LineSpacing = lineSpacing,
        TextAlignment = alignment switch {
            TextHorizontalAlignment.LEFT   => TextAlignment.Start,
            TextHorizontalAlignment.CENTER => TextAlignment.Center,
            TextHorizontalAlignment.RIGHT  => TextAlignment.End,
            _ => throw new ArgumentOutOfRangeException(
                nameof(alignment),
                alignment,
                null),
        },
        HorizontalAlignment = alignment switch {
            TextHorizontalAlignment.LEFT   => HorizontalAlignment.Left,
            TextHorizontalAlignment.CENTER => HorizontalAlignment.Center,
            TextHorizontalAlignment.RIGHT  => HorizontalAlignment.Right,
            _ => throw new ArgumentOutOfRangeException(
                nameof(alignment),
                alignment,
                null),
        },
        VerticalAlignment = VerticalAlignment.Top,
        Origin = origin,
    };

  private static FontFamily LoadEmbeddedFontFamily_(string fontFileName) {
    var resourceName = $"fin.resources.fonts.{fontFileName}";
    using var stream =
        Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName)
        ?? throw new FileNotFoundException(
            $"Embedded font resource '{resourceName}' was not found.");
    return new FontCollection().Add(stream);
  }
}
