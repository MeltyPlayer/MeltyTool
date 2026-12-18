using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using fin.util.progress;

namespace fin.io.bundles;

public sealed class ParallelFileBundleGathererAccumulator
    : IFileBundleGathererAccumulator<
        ParallelFileBundleGathererAccumulator> {
  private readonly DelayedSplitPercentageProgress progress_ = new();
  private readonly List<IFileBundleGatherer> gatherers_ = [];

  public ParallelFileBundleGathererAccumulator Add(
      IFileBundleGatherer gatherer)
    => this.Add(gatherer, out _);

  public ParallelFileBundleGathererAccumulator Add(
      Action<IFileBundleOrganizer, IMutablePercentageProgress> handler)
    => this.Add(handler, out _);

  public ParallelFileBundleGathererAccumulator Add(
      Action<IFileBundleOrganizer> handler)
    => this.Add(handler, out _);

  public ParallelFileBundleGathererAccumulator Add(
      IFileBundleGatherer gatherer,
      out IPercentageProgress progress) {
    progress = this.progress_.Add();
    this.gatherers_.Add(gatherer);
    return this;
  }

  public ParallelFileBundleGathererAccumulator Add(
      Action<IFileBundleOrganizer, IMutablePercentageProgress> handler,
      out IPercentageProgress progress)
    => this.Add(new FileBundleHandlerGatherer(handler), out progress);

  public ParallelFileBundleGathererAccumulator Add(
      Action<IFileBundleOrganizer> handler,
      out IPercentageProgress progress)
    => this.Add(new FileBundleHandlerGathererWithoutProgress(handler),
                out progress);

  public void GatherFileBundles(
      IFileBundleOrganizer organizer,
      IMutablePercentageProgress mutablePercentageProgress) {
    if (this.gatherers_.Count == 0) {
      mutablePercentageProgress.ReportCompletion();
      return;
    }

    var localOrganizers = new FileBundleListOrganizer[this.gatherers_.Count];
    EventHandler<float> onProgressChanged = (_, progress)
        => mutablePercentageProgress.ReportProgress(progress);
    this.progress_.OnProgressChanged += onProgressChanged;

    try {
      Parallel.ForEach(
          Partitioner.Create(
              Enumerable.Range(0, this.gatherers_.Count),
              EnumerablePartitionerOptions.NoBuffering),
          i => {
            var localOrganizer = new FileBundleListOrganizer();
            localOrganizers[i] = localOrganizer;
            this.gatherers_[i]
                .TryToGatherAndReportCompletion(
                    localOrganizer,
                    this.progress_[i]);
          });
    } finally {
      this.progress_.OnProgressChanged -= onProgressChanged;
    }

    for (var i = 0; i < localOrganizers.Length; ++i) {
      var list = localOrganizers[i]?.List;
      if (list == null) {
        continue;
      }

      for (var j = 0; j < list.Count; ++j) {
        organizer.Add(list[j]);
      }
    }

    mutablePercentageProgress.ReportCompletion();
  }
}