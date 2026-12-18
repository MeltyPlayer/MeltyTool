using System;
using System.Threading.Tasks;

using fin.util.tasks;

using uni.games;
using uni.ui.avalonia.io;

namespace uni.ui.avalonia.startup;

/// <summary>
///   Starts gathering file bundles during <see cref="StartupPhase.BACKGROUND_PRE_UI" />
///   when no available extractors still require setup, bounding concurrency so
///   Avalonia platform and GPU prewarm threads stay unstarved.
/// </summary>
public sealed class FileBundleGatherWarmupTask : BStartupTask {
  public override string Name => "FileBundleGatherWarmup";

  protected override async Task ExecuteAsync() {
    var needsConfiguration =
        StartupPipeline.Instance.TryGet<ConfigAndExtractorsWarmupTask>(
            out var configTask)
            ? await configTask.GetResultAsync().ConfigureAwait(false)
            : ExtractorUtil.HasAnyExtractorWhichNeedsConfiguration();

    if (needsConfiguration) {
      return;
    }

    var maxConcurrency = Math.Clamp(Environment.ProcessorCount / 4, 2, 4);
    FileBundleGatherersService.StartBackgroundWarmup(maxConcurrency);
  }
}

