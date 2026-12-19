using System;
using System.Buffers;
using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;
using System.Threading.Tasks;

using schema.binary;

using SixLabors.ImageSharp.PixelFormats;

namespace fin.image.io.dxt;

public sealed class Dxt1ImageReader(
    int width,
    int height,
    int subTileCountInAxis = 2,
    int subTileSizeInAxis = 4,
    bool flipBlocksHorizontally = true)
    : IImageReader<IImage<Rgba32>> {
  private readonly Dxt1TileReader tileReader_
      = new(subTileCountInAxis, subTileSizeInAxis, flipBlocksHorizontally);

  public unsafe IImage<Rgba32> ReadImage(IBinaryReader br) {
    var image = this.tileReader_.CreateImage(width, height);
    using var imageLock = image.UnsafeLock();
    var scan0 = imageLock.pixelScan0;

    var tileSizeInAxis = this.tileReader_.TileWidth;
    var tileXCount = (width + tileSizeInAxis - 1) / tileSizeInAxis;
    var tileYCount = (height + tileSizeInAxis - 1) / tileSizeInAxis;

    var rowSubblockCount = tileXCount * subTileCountInAxis * subTileCountInAxis;
    var allSubBlocksSize = tileYCount * rowSubblockCount * 8;
    var allSubBlocksArray = ArrayPool<byte>.Shared.Rent(allSubBlocksSize);
    try {
      br.ReadBytes(allSubBlocksArray.AsSpan(0, allSubBlocksSize));

      var isOppositeEndian = br.IsOppositeEndiannessOfSystem;
      var exactFit = (width % tileSizeInAxis == 0) &&
                     (height % tileSizeInAxis == 0);
      var subTileCount = subTileCountInAxis;
      var subTileSize = subTileSizeInAxis;
      var flip = flipBlocksHorizontally;
      var w = width;
      var h = height;

      fixed (byte* allSubblocksBase = allSubBlocksArray)
      fixed (uint* lutPtr = DxtTables.CMPR_RGB565_TO_RGBA32)
      fixed (Vector128<byte>* maskPtr = flip
          ? DxtTables.FLIPPED_ROW_MASKS
          : DxtTables.UNFLIPPED_ROW_MASKS) {
        var srcBase = allSubblocksBase;
        var lPtr = lutPtr;
        var mPtr = maskPtr;
        var dstBase = (uint*) scan0;

        if (w * h >= 65536 && subTileSize == 4) {
          Parallel.For(
              0,
              tileYCount,
              tileY => DecodeTileRow_(
                  srcBase + tileY * rowSubblockCount * 8,
                  dstBase,
                  lPtr,
                  mPtr,
                  tileY,
                  tileXCount,
                  tileSizeInAxis,
                  subTileCount,
                  subTileSize,
                  w,
                  h,
                  isOppositeEndian,
                  exactFit,
                  flip));
        } else {
          for (var tileY = 0; tileY < tileYCount; ++tileY) {
            DecodeTileRow_(
                srcBase + tileY * rowSubblockCount * 8,
                dstBase,
                lPtr,
                mPtr,
                tileY,
                tileXCount,
                tileSizeInAxis,
                subTileCount,
                subTileSize,
                w,
                h,
                isOppositeEndian,
                exactFit,
                flip);
          }
        }
      }
    } finally {
      ArrayPool<byte>.Shared.Return(allSubBlocksArray);
    }

    return image;
  }

  [MethodImpl(MethodImplOptions.AggressiveOptimization)]
  private static unsafe void DecodeTileRow_(
      byte* rowSrc,
      uint* scan0,
      uint* rgb565Lut,
      Vector128<byte>* rowMasks,
      int tileY,
      int tileXCount,
      int tileSizeInAxis,
      int subTileCountInAxis,
      int subTileSizeInAxis,
      int width,
      int height,
      bool isOppositeEndian,
      bool exactFit,
      bool flip) {
    var baseY = tileY * tileSizeInAxis;
    for (var tileX = 0; tileX < tileXCount; ++tileX) {
      var baseX = tileX * tileSizeInAxis;
      for (var j = 0; j < subTileCountInAxis; ++j) {
        var imageY = baseY + j * subTileSizeInAxis;
        for (var i = 0; i < subTileCountInAxis; ++i) {
          var imageX = baseX + i * subTileSizeInAxis;

          var block = *(ulong*) rowSrc;
          rowSrc += 8;

          var c0 = (ushort) block;
          var c1 = (ushort) (block >> 16);
          if (isOppositeEndian) {
            c0 = BinaryPrimitives.ReverseEndianness(c0);
            c1 = BinaryPrimitives.ReverseEndianness(c1);
          }

          var palette = DxtTables.ComputeCmprPalette(c0, c1, rgb565Lut);
          var indices = (uint) (block >> 32);

          if (exactFit ||
              (subTileSizeInAxis == 4 &&
               imageX + 4 <= width &&
               imageY + 4 <= height)) {
            DxtTables.Write4x4Block(
                palette,
                rowMasks,
                indices,
                scan0 + imageY * width + imageX,
                width);
          } else {
            Dxt1TileReader.DecodeSubblockClipped(
                palette,
                indices,
                scan0,
                imageX,
                imageY,
                subTileSizeInAxis,
                width,
                height,
                flip);
          }
        }
      }
    }
  }
}
