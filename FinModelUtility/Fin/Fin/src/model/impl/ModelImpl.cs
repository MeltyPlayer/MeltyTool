using System.Collections.Generic;

using fin.io;
using fin.io.bundles;

namespace fin.model.impl;

// TODO: Add logic for optimizing the model.
public sealed class ModelOptions {
  public int VertexCount { get; init; }
  public int VertexCapacity { get; init; }
}

public partial class ModelImpl : IModel {
  public static ModelImpl CreateForViewer(ModelOptions? options = null)
    => new(options) {
        FileBundle = null,
        Files = new HashSet<IReadOnlyStandaloneFile>()
    };

  public ModelImpl(ModelOptions? options = null) {
    this.Skin = new SkinImpl(options);
    this.AnimationManager = new AnimationManagerImpl(this);
  }

  public required IFileBundle FileBundle { get; init; }
  public required IReadOnlySet<IReadOnlyStandaloneFile> Files { get; init; }
}