using System;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;

using fin.image;
using fin.image.formats;
using fin.image.io;
using fin.image.io.dxt;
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
  public unsafe IImage ReadImage(Tg4ImageFileBundle bundle) {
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

    (PixelFormat imageFormat, int blockBytes)? dxtSpec = format switch {
        "DXT1c"      => (PixelFormat.DXT1, 8),
        "DXT1a"      => (PixelFormat.DXT1A, 8),
        "DXT3"       => (PixelFormat.DXT3, 16),
        "DXT5"       => (PixelFormat.DXT5, 16),
        "DXT5_NM"    => (PixelFormat.DXT5, 16),
        "DXT5_YCOCG" => (PixelFormat.DXT5, 16),
        _            => null,
    };

    if (dxtSpec == null) {
      return FinImage.Create1x1FromColor(Color.Magenta);
    }

    var (imageFormat, blockBytes) = dxtSpec.Value;
    var expectedLength = Math.Max(1, (width + 3) >> 2) *
                         Math.Max(1, (height + 3) >> 2) *
                         blockBytes;

    using var dataS = dataFile.OpenRead();
    var byteCount = (int) Math.Min(expectedLength, dataS.Length);
    var compressedBytes = GC.AllocateUninitializedArray<byte>(byteCount);
    dataS.ReadExactly(compressedBytes);

    var isNormal = format == "DXT5_NM";
    var isYCoCg = format == "DXT5_YCOCG";
    if (!isNormal && !isYCoCg) {
      return new DxtCompressedImage(
          imageFormat,
          width,
          height,
          compressedBytes);
    }

    var rgbaImage = DxtDecoder.DecodeDxt5(compressedBytes, width, height);
    using var dstLock = rgbaImage.UnsafeLock();
    var pixels = dstLock.pixelScan0;
    var pixelCount = dstLock.lengthInPixels;

    if (isNormal) {
      for (var i = 0; i < pixelCount; ++i) {
        var src = pixels[i];
        var nx = src.A / 255f * 2f - 1f;
        var ny = src.G / 255f * 2f - 1f;
        var nz = MathF.Sqrt(MathF.Max(0f, 1f - nx * nx - ny * ny));
        var bz = (byte) Math.Clamp(MathF.Round((nz * 0.5f + 0.5f) * 255f),
                                   0f,
                                   255f);
        pixels[i] = new Rgba32(src.A, src.G, bz, 255);
      }
    } else {
      const float offset = 128f / 255f;
      for (var i = 0; i < pixelCount; ++i) {
        var src = pixels[i];
        var scale = src.B / 8f + 1f;
        var co = (src.R / 255f - offset) / scale;
        var cg = (src.G / 255f - offset) / scale;
        var lum = src.A / 255f;

        var r = (byte) Math.Clamp(MathF.Round((lum + co - cg) * 255f), 0f, 255f);
        var g = (byte) Math.Clamp(MathF.Round((lum + cg) * 255f), 0f, 255f);
        var b = (byte) Math.Clamp(MathF.Round((lum - co - cg) * 255f), 0f, 255f);
        pixels[i] = new Rgba32(r, g, b, 255);
      }
    }

    return rgbaImage;
  }
}