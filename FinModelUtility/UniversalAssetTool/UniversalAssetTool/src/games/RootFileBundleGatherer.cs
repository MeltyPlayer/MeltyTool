using fin.io.bundles;
using fin.util.progress;

using uni.config;

namespace uni.games;

public sealed class RootFileBundleGatherer {
  // Schedule known multi-second gatherers first (longest processing time first)
  // so no-buffering parallel execution overlaps their tails with faster games.
  private static readonly Dictionary<string, int> PRIORITY_BY_NAME_ = new() {
      ["majoras_mask_3d"] = 0,
      ["hp_chamber_of_secrets"] = 1,
      ["luigis_mansion_3d"] = 2,
      ["professor_layton_vs_phoenix_wright"] = 3,
      ["dead_space_1"] = 4,
      ["ocarina_of_time_3d"] = 5,
  };

  public IFileBundleDirectory GatherAllFiles(
      IMutablePercentageProgress mutablePercentageProgress,
      out IReadOnlyList<(INamedFileBundleGatherer gatherer,
          IPercentageProgress progress)> gatherersAndProgresses)
    => this.GatherAllFiles(mutablePercentageProgress,
                           null,
                           out gatherersAndProgresses);

  public IFileBundleDirectory GatherAllFiles(
      IMutablePercentageProgress mutablePercentageProgress,
      Action<IReadOnlyList<(INamedFileBundleGatherer gatherer,
          IPercentageProgress progress)>>? onGatherersInitialized,
      out IReadOnlyList<(INamedFileBundleGatherer gatherer,
          IPercentageProgress progress)> gatherersAndProgresses,
      int? maxDegreeOfParallelism = null) {
    var configuredExtractors
        = Config.Instance.Extractor.GamesToExtract?.Where(p => p.Value)
                .Select(p => p.Key)
                .ToHashSet() ?? [];

    var enabledGatherers = new List<INamedFileBundleGatherer>();
    foreach (var gatherer in ExtractorUtil.GetAllExtractors()) {
      if (!gatherer.IsListed || configuredExtractors.Contains(gatherer.Name)) {
        enabledGatherers.Add(gatherer);
      }
    }

    var mutableGatherersAndProgresses
        = new (INamedFileBundleGatherer gatherer, IPercentageProgress progress)[
            enabledGatherers.Count];

    IFileBundleGatherer rootGatherer;
    if (Config.Instance.Extractor.ExtractRomsInParallel) {
      var scheduledGatherers = enabledGatherers
          .Select((gatherer, originalIndex) => (
              gatherer,
              originalIndex,
              priority: PRIORITY_BY_NAME_.GetValueOrDefault(
                  gatherer.Name,
                  int.MaxValue)))
          .OrderBy(t => t.priority)
          .ThenBy(t => t.originalIndex);

      var accumulator = new ParallelFileBundleGathererAccumulator(
          maxDegreeOfParallelism);
      foreach (var (gatherer, originalIndex, _) in scheduledGatherers) {
        accumulator.Add(gatherer, out var progress);
        mutableGatherersAndProgresses[originalIndex] = (gatherer, progress);
      }

      rootGatherer = accumulator;
    } else {
      var accumulator = new FileBundleGathererAccumulator();
      for (var i = 0; i < enabledGatherers.Count; i++) {
        var gatherer = enabledGatherers[i];
        accumulator.Add(gatherer, out var progress);
        mutableGatherersAndProgresses[i] = (gatherer, progress);
      }

      rootGatherer = accumulator;
    }

    gatherersAndProgresses = mutableGatherersAndProgresses;
    onGatherersInitialized?.Invoke(gatherersAndProgresses);

    var organizer = new FileBundleTreeOrganizer();
    rootGatherer.GatherFileBundles(
        organizer,
        mutablePercentageProgress.Scale(0f, 0.92f));
    var root = organizer.CleanUpAndGetRoot();
    mutablePercentageProgress.ReportProgressAndCompletion();
    return root;
  }
}