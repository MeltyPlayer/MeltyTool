using System;

namespace fin.util.progress;

public static class SplitPercentageProgressExtensions {
  public static void ReportProgressAndCompletion(
      this IMutablePercentageProgress p) {
    p.ReportProgress(1);
    p.ReportCompletion();
  }

  public static IMutablePercentageProgress AsValueless<T>(
      this IMutablePercentageProgressValue<T> p) {
    var percentageProgress = new PercentageProgress();

    percentageProgress.OnProgressChanged
        += (_, progress) => p.ReportProgress(progress);

    return percentageProgress;
  }

  /// <summary>
  ///   Creates a sub-progress whose [0, 1] range maps to [min, max] on
  ///   <paramref name="target" />.
  /// </summary>
  public static IMutablePercentageProgress Scale(
      this IMutablePercentageProgress target,
      float min,
      float max,
      bool reportCompletionAtEnd = false) {
    var impl = new PercentageProgress();
    impl.OnProgressChanged += (_, progress)
        => target.ReportProgress(
            min + (max - min) * Math.Clamp(progress, 0f, 1f));
    impl.OnComplete += (_, _) => {
      target.ReportProgress(max);
      if (reportCompletionAtEnd) {
        target.ReportCompletion();
      }
    };
    return impl;
  }

  public static UpFrontSplitPercentageProgress Split(
      this IMutablePercentageProgress p,
      int numBuckets) {
    var impl = new UpFrontSplitPercentageProgress(numBuckets);

    impl.OnProgressChanged += (_, progress) => p.ReportProgress(progress);
    impl.OnComplete += (_, _) => p.ReportCompletion();

    return impl;
  }
}