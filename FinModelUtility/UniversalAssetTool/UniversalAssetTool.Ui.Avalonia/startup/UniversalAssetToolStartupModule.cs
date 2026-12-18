using fin.ui.avalonia.startup;
using fin.util.tasks;

using uni.games;

namespace uni.ui.avalonia.startup;

public sealed class UniversalAssetToolStartupModule : IStartupModule {
  public void RegisterTasks(StartupPipeline pipeline) {
    pipeline.RegisterModule(new FinAvaloniaStartupModule());
    pipeline.Register(new ConfigAndExtractorsWarmupTask());
    pipeline.Register(new FileBundleGatherWarmupTask());
  }
}

