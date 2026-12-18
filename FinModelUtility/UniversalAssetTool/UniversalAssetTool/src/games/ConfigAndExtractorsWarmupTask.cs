using System.Threading.Tasks;

using fin.util.tasks;

namespace uni.games;

/// <summary>
///   Loads <see cref="uni.config.Config"/>, builds the extractor catalog, and
///   checks whether any available extractors still require setup in the
///   background before the main window is constructed.
/// </summary>
public sealed class ConfigAndExtractorsWarmupTask : BStartupTask<bool> {
  public override string Name => "ConfigAndExtractorsWarmup";

  protected override Task<bool> ExecuteAsync()
    => Task.FromResult(ExtractorUtil.HasAnyExtractorWhichNeedsConfiguration());
}

