using fin.io;
using fin.model;
using fin.model.impl;
using fin.model.io;
using fin.model.io.importers;
using fin.util.sets;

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

    return finModel;
  }
}