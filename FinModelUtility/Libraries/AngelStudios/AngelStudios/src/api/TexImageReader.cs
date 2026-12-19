using System;
using System.Drawing;

using fin.image;
using fin.image.formats;
using fin.image.io;
using fin.image.io.pixel;
using fin.io;

using schema.binary;


namespace xmod.api;

public sealed class TexImageReader {
  public IImage ReadImage(IReadOnlyStandaloneFile texFile) {
    using var br = new SchemaBinaryReader(texFile.OpenRead());
    var width = br.ReadUInt16();
    var height = br.ReadUInt16();
    var imageType = br.ReadUInt16();
    var mipmapCount = br.ReadUInt16();
    var unk = br.ReadUInt16();
    var flags = br.ReadUInt32();

    // Tries to read the simple formats first.
    switch (imageType) {
      case 18:
        return PixelImageReader.New(width, height, new Rgba32PixelReader())
                               .ReadImage(br);
    }

    (PixelFormat pixelFormat, int blockBytes)? dxtSpec = imageType switch {
        22 => (PixelFormat.DXT1, 8),
        14 => (PixelFormat.DXT3, 16),
        26 => (PixelFormat.DXT5, 16),
        _  => null,
    };
    if (dxtSpec == null) {
      return FinImage.Create1x1FromColor(Color.Magenta);
    }

    var (pixelFormat, blockBytes) = dxtSpec.Value;
    var expectedLength = Math.Max(1, (width + 3) >> 2) *
                         Math.Max(1, (height + 3) >> 2) *
                         blockBytes;

    br.Position = 0xe;
    var bytes = br.ReadBytes(expectedLength);

    return new DxtCompressedImage(pixelFormat, width, height, bytes);
  }
}