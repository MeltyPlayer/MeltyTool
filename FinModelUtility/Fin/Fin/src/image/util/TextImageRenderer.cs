using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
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
      return new Rgba32Image(PixelFormat.RGBA8888,
                             CreateTransparentImage_(1, 1, color));
    }

    var (_, minX, minY, width, height, baselineY)
        = MeasureLayout_(text, font, alignment, lineSpacing);

    var drawOptions = CreateOptions_(
        font,
        alignment,
        new PointF(-minX, -minY),
        lineSpacing);

    var image = CreateTransparentImage_(width, height, color);
    image.Mutate(ctx => ctx.DrawText(drawOptions, text, color));
    ForceStraightRgb_(image, color);
    metrics = new TextLayoutMetrics(width,
                                    height,
                                    baselineY - minY,
                                    pixelsPerEm);
    return new Rgba32Image(PixelFormat.RGBA8888, image);
  }

  public static IImage RenderVerticalColumnToImage(
      string text,
      Font font,
      SixLabors.ImageSharp.Color color,
      out TextLayoutMetrics metrics) {
    var pixelsPerEm = GetPixelsPerEm(font);
    if (string.IsNullOrWhiteSpace(text)) {
      metrics = new TextLayoutMetrics(1, 1, 0, pixelsPerEm);
      return new Rgba32Image(PixelFormat.RGBA8888,
                             CreateTransparentImage_(1, 1, color));
    }

    var glyphs = new List<(string text, float minX, int width, float baselineY,
        float topY, float bottomY)>();
    var maxWidth = 1;
    var yOffset = 0f;
    var minY = float.MaxValue;
    var maxY = float.MinValue;

    foreach (var rune in text.EnumerateRunes()) {
      var ch = rune.ToString();
      if (!string.IsNullOrWhiteSpace(ch)) {
        var (bounds, chMinX, _, chWidth, _, chBaselineY) = MeasureLayout_(
            ch,
            font,
            TextHorizontalAlignment.CENTER,
            1f);
        var top = yOffset + bounds.Top - chBaselineY + pixelsPerEm * 0.8f;
        var bottom = yOffset + bounds.Bottom - chBaselineY + pixelsPerEm * 0.8f;
        minY = MathF.Min(minY, top);
        maxY = MathF.Max(maxY, bottom);
        maxWidth = Math.Max(maxWidth, chWidth);
        glyphs.Add((ch, chMinX, chWidth, yOffset + pixelsPerEm * 0.8f - chBaselineY, top, bottom));
      } else {
        minY = MathF.Min(minY, yOffset);
        maxY = MathF.Max(maxY, yOffset + pixelsPerEm);
      }

      yOffset += pixelsPerEm;
    }

    if (glyphs.Count == 0) {
      metrics = new TextLayoutMetrics(1, 1, 0, pixelsPerEm);
      return new Rgba32Image(PixelFormat.RGBA8888,
                             CreateTransparentImage_(1, 1, color));
    }

    var floorMinY = MathF.Floor(minY);
    var totalHeight = Math.Max(1, (int) (MathF.Ceiling(maxY) - floorMinY));
    var image = CreateTransparentImage_(maxWidth, totalHeight, color);
    image.Mutate(ctx => {
      foreach (var (ch, _, _, glyphTopOffset, _, _) in glyphs) {
        var opts = CreateOptions_(
            font,
            TextHorizontalAlignment.CENTER,
            new PointF(maxWidth * 0.5f, glyphTopOffset - floorMinY),
            1f);
        ctx.DrawText(opts, ch, color);
      }
    });
    ForceStraightRgb_(image, color);

    metrics = new TextLayoutMetrics(
        maxWidth,
        totalHeight,
        pixelsPerEm * 0.8f - floorMinY,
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

  private static Image<Rgba32> CreateTransparentImage_(
      int width,
      int height,
      SixLabors.ImageSharp.Color color) {
    var background = color.ToPixel<Rgba32>();
    background.A = 0;
    return new Image<Rgba32>(width, height, background);
  }

  private static void ForceStraightRgb_(
      Image<Rgba32> image,
      SixLabors.ImageSharp.Color color) {
    // ImageSharp DrawText overwrites untouched/covered pixels using premultiplied
    // blending over transparent black, leaving (0,0,0,0) around glyphs that causes
    // dark fringes under bilinear filtering and mipmapping. Reset all RGB channels
    // to straight text color while keeping the rendered alpha coverage intact.
    var rgb = color.ToPixel<Rgba32>();
    image.ProcessPixelRows(accessor => {
      for (var y = 0; y < accessor.Height; ++y) {
        var row = accessor.GetRowSpan(y);
        for (var x = 0; x < row.Length; ++x) {
          ref var pixel = ref row[x];
          pixel.R = rgb.R;
          pixel.G = rgb.G;
          pixel.B = rgb.B;
        }
      }
    });
  }

  private static FontFamily LoadEmbeddedFontFamily_(string fontFileName) {
    var resourceName = $"fin.resources.fonts.{fontFileName}";
    using var stream =
        Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName)
        ?? throw new FileNotFoundException(
            $"Embedded font resource '{resourceName}' was not found.");
    return new FontCollection().Add(stream);
  }
}
