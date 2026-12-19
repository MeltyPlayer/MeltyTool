using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using fin.image.formats;
using fin.image.io.dxt;

using Pfim;

using SixLabors.ImageSharp.PixelFormats;

namespace fin.image;

public sealed class DdsReader {
  private const uint DDS_MAGIC_ = 0x20534444u; // "DDS "
  private const uint DDPF_FOURCC_ = 0x4u;
  private const uint DDSCAPS2_CUBEMAP_OR_VOLUME_ = 0x200200u;

  public unsafe IMipMap<IImage> Read(Stream stream) {
    if (stream.CanSeek && TryReadCompressedDds_(stream, out var fastMipMap)) {
      return fastMipMap!;
    }

    using var pfimImage = Pfimage.FromStream(stream);

    return MipMapUtil.From(
        pfimImage.MipMaps.Select(pfimMipMap => {
                   var mmWidth = pfimMipMap.Width;
                   var mmHeight = pfimMipMap.Height;

                   fixed (byte* imagePtr = pfimImage.Data) {
                     var byteSrcPtr = imagePtr + pfimMipMap.DataOffset;

                     switch (pfimImage.Format) {
                       case ImageFormat.Rgba32: {
                         var image = new Rgba32Image(
                             PixelFormat.RGBA8888,
                             mmWidth,
                             mmHeight);
                         using var imageLock = image.UnsafeLock();
                         DxtDecoder.BgraToRgba(
                             byteSrcPtr,
                             imageLock.byteScan0,
                             mmWidth * mmHeight);

                         return image as IImage;
                       }
                       case ImageFormat.Rgb24: {
                         var image = new Rgb24Image(
                             PixelFormat.RGB888,
                             mmWidth,
                             mmHeight);
                         using var imageLock = image.UnsafeLock();
                         var dstPtr = (byte*) imageLock.pixelScan0;
                         var pixelCount = mmWidth * mmHeight;
                         for (var i = 0; i < pixelCount; ++i) {
                           var srcOffset = i * 3;
                           var dstOffset = i * 3;
                           dstPtr[dstOffset + 0] = byteSrcPtr[srcOffset + 2];
                           dstPtr[dstOffset + 1] = byteSrcPtr[srcOffset + 1];
                           dstPtr[dstOffset + 2] = byteSrcPtr[srcOffset + 0];
                         }

                         return image;
                       }
                       default:
                         throw new NotImplementedException(
                             $"Unsupported Pfim format: {pfimImage.Format}");
                     }
                   }
                 })
                 .ToList());
  }

  private static bool TryReadCompressedDds_(
      Stream stream,
      out IMipMap<IImage>? mipMap) {
    mipMap = null;
    var startPos = stream.Position;
    var remaining = stream.Length - startPos;
    if (remaining < 128) {
      return false;
    }

    Span<byte> header = stackalloc byte[128];
    stream.ReadExactly(header);

    var magic = BinaryPrimitives.ReadUInt32LittleEndian(header);
    var headerSize = BinaryPrimitives.ReadUInt32LittleEndian(header[4..]);
    var pfSize = BinaryPrimitives.ReadUInt32LittleEndian(header[76..]);
    if (magic != DDS_MAGIC_ || headerSize != 124 || pfSize != 32) {
      stream.Position = startPos;
      return false;
    }

    var caps2 = BinaryPrimitives.ReadUInt32LittleEndian(header[112..]);
    if ((caps2 & DDSCAPS2_CUBEMAP_OR_VOLUME_) != 0) {
      stream.Position = startPos;
      return false;
    }

    var pfFlags = BinaryPrimitives.ReadUInt32LittleEndian(header[80..]);
    if ((pfFlags & DDPF_FOURCC_) == 0) {
      stream.Position = startPos;
      return false;
    }

    var fourCc = BinaryPrimitives.ReadUInt32LittleEndian(header[84..]);
    (PixelFormat format, int blockBytes) = fourCc switch {
        0x31545844u => (PixelFormat.DXT1A, 8),  // "DXT1"
        0x33545844u => (PixelFormat.DXT3, 16),  // "DXT3"
        0x35545844u => (PixelFormat.DXT5, 16),  // "DXT5"
        _           => default,
    };
    if (blockBytes == 0) {
      stream.Position = startPos;
      return false;
    }

    var height = (int) BinaryPrimitives.ReadUInt32LittleEndian(header[12..]);
    var width = (int) BinaryPrimitives.ReadUInt32LittleEndian(header[16..]);
    var mipmapCount = Math.Max(
        1,
        (int) BinaryPrimitives.ReadUInt32LittleEndian(header[28..]));
    if (width <= 0 || height <= 0) {
      stream.Position = startPos;
      return false;
    }

    var levels = new List<IMipMapLevel<IImage>>(mipmapCount);
    for (var i = 0; i < mipmapCount; ++i) {
      var mmWidth = Math.Max(1, width >> i);
      var mmHeight = Math.Max(1, height >> i);
      var mmSize = Math.Max(1, (mmWidth + 3) >> 2) *
                   Math.Max(1, (mmHeight + 3) >> 2) *
                   blockBytes;

      if (stream.Length - stream.Position < mmSize) {
        if (i == 0) {
          stream.Position = startPos;
          return false;
        }

        break;
      }

      var data = GC.AllocateUninitializedArray<byte>(mmSize);
      stream.ReadExactly(data);
      levels.Add(
          MipMapUtil.From(
              new DxtCompressedImage(format, mmWidth, mmHeight, data)));
    }

    mipMap = new MipMap<IImage>(levels);
    return true;
  }
}