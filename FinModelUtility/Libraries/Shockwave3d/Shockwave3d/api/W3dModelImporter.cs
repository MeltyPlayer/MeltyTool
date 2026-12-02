using System.IO;
using System.IO.Compression;
using System.Linq;

using fin.image;
using fin.image.io;
using fin.image.io.pixel;
using fin.image.io.tile;
using fin.io;
using fin.model;
using fin.model.impl;
using fin.model.io;
using fin.model.io.importers;
using fin.util.sets;
using fin.util.streams;

using schema.binary;

namespace shockwave3d.schema.w3d;

public sealed record W3dModelFileBundle(IReadOnlyTreeFile MainFile)
    : IModelFileBundle<W3dModelFileBundle, W3dModelImporter>;

public sealed class W3dModelImporter
    : IModelImporter<W3dModelImporter, W3dModelFileBundle> {
  public IModel Import(W3dModelFileBundle fileBundle) {
    var finModel = new ModelImpl {
        FileBundle = fileBundle,
        Files = fileBundle.MainFile.AsFileSet(),
    };

    var w3d = fileBundle.MainFile.ReadNew<W3d>(Endianness.LittleEndian);

    foreach (var textureDataBlockData in w3d.Blocks.Select(b => b.Data)
                                            .OfType<TextureDataBlockData>()) {
      ITexture? texture = null;
      switch (textureDataBlockData.ImageType) {
        case 1: {
          var img = FinImage.FromStream(
              new MemoryStream(textureDataBlockData.Bytes));
          texture = finModel.MaterialManager.CreateTexture(img);
          break;
        }
        case 3: {
          using var br = new SchemaBinaryReader(textureDataBlockData.Bytes,
                                                Endianness.LittleEndian);
          var width = br.ReadInt32();
          var height = br.ReadInt32();
          var compressedSize = br.ReadUInt32();
          var compressedBytes = br.ReadBytes(compressedSize);

          var decompressedBytes = new ZLibStream(
              new MemoryStream(compressedBytes),
              CompressionMode.Decompress).ReadAllBytesWithoutKnowingLength();

          using var imageBr = new SchemaBinaryReader(decompressedBytes,
            Endianness.LittleEndian);
          var img = PixelImageReader
                    .New(width,
                         height,
                         new UpsideDownPixelIndexer(
                             new BasicPixelIndexer(width),
                             height),
                         new L8PixelReader())
                    .ReadImage(imageBr);
          texture = finModel.MaterialManager.CreateTexture(img);
          break;
        }
        default: break;
      }

      texture?.Name = textureDataBlockData.Name.Value;
    }

    return finModel;
  }
}