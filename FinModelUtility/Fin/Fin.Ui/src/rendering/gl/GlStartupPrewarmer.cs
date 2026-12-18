using System.Collections.Generic;

using fin.ui.rendering.viewer;

namespace fin.ui.rendering.gl;

public static class GlStartupPrewarmer {
  public static IReadOnlyList<GlShaderProgram> PrewarmStartupShaders() {
    var (skyboxVert, skyboxFrag) = SkyboxRenderer.GetShaderSources();
    var skyboxProgram = GlShaderProgram.FromShaders(skyboxVert, skyboxFrag);
    skyboxProgram.EnsureLinked();

    var (gridVert, gridFrag) = InfiniteGridRenderer.GetShaderSources();
    var gridProgram = GlShaderProgram.FromShaders(gridVert, gridFrag);
    gridProgram.EnsureLinked();

    return [skyboxProgram, gridProgram];
  }
}

