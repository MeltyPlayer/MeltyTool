using System.IO;

using fin.common;
using fin.ui.avalonia.startup;
using fin.ui.rendering.gl;
using fin.util.tasks;

using uni.games;

namespace uni.ui.avalonia.startup;

public sealed class UniversalAssetToolStartupModule : IStartupModule {
  public void RegisterTasks(StartupPipeline pipeline) {
    GlShaderBinaryCache.SetCacheDirectoryProvider(
        static () => Path.Join(
            DirectoryConstants.BASE_DIRECTORY.FullPath,
            "cache",
            "shaders"));
    pipeline.RegisterModule(new FinAvaloniaStartupModule());
    pipeline.Register(new ConfigAndExtractorsWarmupTask());
    pipeline.Register(new FileBundleGatherWarmupTask());
  }
}

