using System;
using System.Collections.Generic;
using System.Linq;

using fin.model;

namespace fin.scene.instance;

public partial class SceneInstanceImpl(IReadOnlyScene scene)
    : ISceneInstance {
  ~SceneInstanceImpl() => this.ReleaseUnmanagedResources_();

  public void Dispose() {
    this.ReleaseUnmanagedResources_();
    GC.SuppressFinalize(this);
  }

  private void ReleaseUnmanagedResources_() {
    foreach (var area in this.Areas) {
      area.Dispose();
    }
  }

  public IReadOnlyScene Definition => scene;

  public IReadOnlyList<ISceneAreaInstance> Areas { get; }
    = scene.Areas
           .Select(a => new SceneAreaInstanceImpl(a))
           .ToArray();

  public void Tick() {
    for (var i = 0; i < this.Areas.Count; ++i) {
      this.Areas[i].Tick();
    }
  }

  // TODO: Clone lighting here instead?

  public IReadOnlyLighting? Lighting => scene.Lighting;
}