using System;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;

using fin.image.formats;

using schema.binary;

using SixLabors.ImageSharp.PixelFormats;

namespace fin.image.io.dxt;

public readonly struct Dxt1TileReader(
    int subTileCountInAxis = 2,
    int subTileSizeInAxis = 4,
    bool flipBlocksHorizontally = true)
    : IUnsafeTileReader<Rgba32> {
  public IImage<Rgba32> CreateImage(int width, int height)
    => new Rgba32Image(PixelFormat.DXT1A, width, height);

  private readonly int tileSizeInAxis_
      = subTileCountInAxis * subTileSizeInAxis;

  public int TileWidth => this.tileSizeInAxis_;
  public int TileHeight => this.tileSizeInAxis_;

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public unsafe void Decode(IBinaryReader br,
                            Rgba32* scan0,
                            int tileX,
                            int tileY,
                            int imageWidth,
                            int imageHeight) {
    Span<ushort> shortBuffer = stackalloc ushort[2];
    Span<byte> indicesBuffer = stackalloc byte[4];

    fixed (uint* lutPtr = DxtTables.CMPR_RGB565_TO_RGBA32)
    fixed (Vector128<byte>* maskPtr = flipBlocksHorizontally
        ? DxtTables.FLIPPED_ROW_MASKS
        : DxtTables.UNFLIPPED_ROW_MASKS) {
      var dstBase = (uint*) scan0;
      for (var j = 0; j < subTileCountInAxis; ++j) {
        var imageY = tileY * this.TileHeight + j * subTileSizeInAxis;
        for (var i = 0; i < subTileCountInAxis; ++i) {
          var imageX = tileX * this.TileWidth + i * subTileSizeInAxis;
          br.ReadUInt16s(shortBuffer);
          br.ReadBytes(indicesBuffer);

          var palette = DxtTables.ComputeCmprPalette(
              shortBuffer[0],
              shortBuffer[1],
              lutPtr);
          var indices = Unsafe.ReadUnaligned<uint>(ref indicesBuffer[0]);

          if (subTileSizeInAxis == 4 &&
              imageX + 4 <= imageWidth &&
              imageY + 4 <= imageHeight) {
            DxtTables.Write4x4Block(
                palette,
                maskPtr,
                indices,
                dstBase + imageY * imageWidth + imageX,
                imageWidth);
          } else {
            DecodeSubblockClipped(
                palette,
                indices,
                dstBase,
                imageX,
                imageY,
                subTileSizeInAxis,
                imageWidth,
                imageHeight,
                flipBlocksHorizontally);
          }
        }
      }
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  internal static unsafe void DecodeSubblockClipped(
      Vector128<byte> paletteVec,
      uint indices,
      uint* scan0,
      int imageX,
      int imageY,
      int subTileSizeInAxis,
      int imageWidth,
      int imageHeight,
      bool flip) {
    var palette = paletteVec.AsUInt32();
    for (var j = 0; j < subTileSizeInAxis; ++j) {
      if (imageY + j >= imageHeight) {
        break;
      }

      var rowIndices = (byte) (indices >> (j * 8));
      var dst = scan0 + (imageY + j) * imageWidth + imageX;
      for (var i = 0; i < subTileSizeInAxis; ++i) {
        if (imageX + i >= imageWidth) {
          break;
        }

        var shiftIndexAmount = !flip ? i : 3 - i;
        var index = (rowIndices >> (2 * shiftIndexAmount)) & 0b11;
        dst[i] = palette.GetElement(index);
      }
    }
  }
}
