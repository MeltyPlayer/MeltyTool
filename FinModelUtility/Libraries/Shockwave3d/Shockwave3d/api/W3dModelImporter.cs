using System.IO;
using System.Linq;

using fin.image;
using fin.io;
using fin.model;
using fin.model.impl;
using fin.model.io;
using fin.model.io.importers;
using fin.util.sets;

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
      if (textureDataBlockData.ImageType == 1) {
        var img = FinImage.FromStream(
            new MemoryStream(textureDataBlockData.Bytes));
        finModel.MaterialManager.CreateTexture(img);
      }
    }

    return finModel;
  }
}