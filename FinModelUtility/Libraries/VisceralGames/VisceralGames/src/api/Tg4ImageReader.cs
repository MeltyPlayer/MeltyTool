using System.Drawing;

using BCnEncoder.Decoder;
using BCnEncoder.Shared;

using CommunityToolkit.HighPerformance;

using fin.image;
using fin.image.formats;
using fin.image.io;
using fin.image.io.pixel;
using fin.io;

using schema.binary;

using SixLabors.ImageSharp.PixelFormats;

namespace visceral.api;

public record Tg4ImageFileBundle {
  public required IReadOnlyTreeFile Tg4hFile { get; init; }
  public required IReadOnlyTreeFile Tg4dFile { get; init; }
}

public sealed class Tg4ImageReader {
  public IImage ReadImage(Tg4ImageFileBundle bundle) {
    var headerFile = bundle.Tg4hFile;
    var dataFile = bundle.Tg4dFile;

    using var headerEr =
        new SchemaBinaryReader(headerFile.OpenRead(),
                               Endianness.LittleEndian);

    var directoryOffset = headerEr.ReadUInt32();

    headerEr.Position = 0x18;
    var fileNameOffset = headerEr.ReadUInt32();
    var fileSize = headerEr.ReadUInt32();
    var width = headerEr.ReadUInt16();
    var height = headerEr.ReadUInt16();

    headerEr.Position = 0x2C;
    var formatOffsetOffset = headerEr.ReadUInt32();
    headerEr.Position = formatOffsetOffset + 1;
    var formatOffset = headerEr.ReadUInt32();
    headerEr.Position = formatOffset;
    var format = headerEr.ReadNullTerminatedString();

    // Try to handle easy formats first.
    switch (format) {
      case "L8A8": {
        using var dataBr = dataFile.OpenReadAsBinary();
        return PixelImageReader.New(width, height, new Al16PixelReader())
                               .ReadImage(dataBr);
      }
      case "R5G6B5": {
        using var dataBr = dataFile.OpenReadAsBinary();
        return PixelImageReader.New(width, height, new Rgb565PixelReader())
                               .ReadImage(dataBr);
      }
      case "RGB5A1": {
        using var dataBr = dataFile.OpenReadAsBinary();
        return PixelImageReader.New(width, height, new Rgba5551PixelReader())
                               .ReadImage(dataBr);
      }
      case "RGBA4": {
        using var dataBr = dataFile.OpenReadAsBinary();
        return PixelImageReader.New(width, height, new Rgba4444PixelReader())
                               .ReadImage(dataBr);
      }
      case "RGBA8":
      case "RGBX8": {
        using var dataBr = dataFile.OpenReadAsBinary();
        return PixelImageReader.New(width, height, new Rgba32PixelReader())
                               .ReadImage(dataBr);
      }
      case "RGB8": {
        using var dataBr = dataFile.OpenReadAsBinary();
        return PixelImageReader.New(width, height, new Rgb24PixelReader())
                               .ReadImage(dataBr);
      }
    }

    CompressionFormat? compressionFormat = format switch {
        "DXT1c"      => CompressionFormat.Bc1,
        "DXT1a"      => CompressionFormat.Bc1WithAlpha,
        "DXT3"       => CompressionFormat.Bc2,
        "DXT5"       => CompressionFormat.Bc3,
        "DXT5_NM"    => CompressionFormat.Bc3,
        "DXT5_YCOCG" => CompressionFormat.Bc3,
        _            => null,
    };

    if (compressionFormat == null) {
      return FinImage.Create1x1FromColor(Color.Magenta);
    }

    var isNormal = format == "DXT5_NM";
    var isYCoCg = format == "DXT5_YCOCG";

    var imageFormat = compressionFormat switch {
        CompressionFormat.Bc1          => PixelFormat.DXT1,
        CompressionFormat.Bc1WithAlpha => PixelFormat.DXT1A,
        CompressionFormat.Bc2          => PixelFormat.DXT3,
        CompressionFormat.Bc3          => PixelFormat.DXT5,
        _                              => throw new ArgumentOutOfRangeException()
    };

    var bcDecoder = new BcDecoder();
    bcDecoder.Options.IsParallel = true;

    using var dataS = dataFile.OpenRead();
    var loadedDxt = bcDecoder
                    .DecodeRaw(dataS, width, height, compressionFormat.Value)
                    .AsSpan();

    var rgbaImage = new Rgba32Image(imageFormat, width, height);
    using var dstLock = rgbaImage.Lock();

    if (isNormal) {
      var dst = dstLock.Pixels;
      for (var y = 0; y < height; y++) {
        for (var x = 0; x < width; ++x) {
          var i = y * width + x;

          var src = loadedDxt[i];
          var nx = src.a / 255f * 2f - 1f;
          var ny = src.g / 255f * 2f - 1f;
          var nz = MathF.Sqrt(MathF.Max(0f, 1f - nx * nx - ny * ny));
          var bz = (byte) Math.Clamp(MathF.Round((nz * 0.5f + 0.5f) * 255f),
                                     0f,
                                     255f);
          dst[i] = new Rgba32(src.a, src.g, bz, 255);
        }
      }
    } else if (isYCoCg) {
      var dst = dstLock.Pixels;
      const float offset = 128f / 255f;
      for (var y = 0; y < height; y++) {
        for (var x = 0; x < width; ++x) {
          var i = y * width + x;

          var src = loadedDxt[i];
          var scale = src.b / 8f + 1f;
          var co = (src.r / 255f - offset) / scale;
          var cg = (src.g / 255f - offset) / scale;
          var lum = src.a / 255f;

          var r = (byte) Math.Clamp(MathF.Round((lum + co - cg) * 255f), 0f, 255f);
          var g = (byte) Math.Clamp(MathF.Round((lum + cg) * 255f), 0f, 255f);
          var b = (byte) Math.Clamp(MathF.Round((lum - co - cg) * 255f), 0f, 255f);
          dst[i] = new Rgba32(r, g, b, 255);
        }
      }
    } else {
      loadedDxt.AsBytes().CopyTo(dstLock.Bytes);
    }

    return rgbaImage;
  }
}