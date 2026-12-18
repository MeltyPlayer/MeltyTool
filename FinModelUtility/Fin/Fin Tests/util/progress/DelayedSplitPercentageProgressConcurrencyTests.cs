using System;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

namespace fin.util.progress;

public sealed class DelayedSplitPercentageProgressConcurrencyTests {
  [Test]
  public void TestOnProgressChangedRunsOutsideLockWithoutDeadlock() {
    var progress = new DelayedSplitPercentageProgress(2);
    progress.Add();
    progress.Add();
    using var workerFinished = new ManualResetEventSlim(false);
    Exception? workerException = null;
    var triggered = 0;

    progress.OnProgressChanged += (_, _) => {
      if (Interlocked.Exchange(ref triggered, 1) != 0) {
        return;
      }

      var thread = new Thread(() => {
        try {
          progress[1].ReportProgress(0.5f);
        } catch (Exception e) {
          workerException = e;
        } finally {
          workerFinished.Set();
        }
      });
      thread.Start();

      Assert.That(workerFinished.Wait(TimeSpan.FromSeconds(5)), Is.True);
    };

    progress[0].ReportProgress(0.5f);

    Assert.That(workerException, Is.Null);
    Assert.That(progress.Progress, Is.EqualTo(0.5f).Within(0.0001f));
  }

  [Test]
  public void TestParallelProgressAndCompletion() {
    const int count = 32;
    var progress = new DelayedSplitPercentageProgress(count);
    for (var i = 0; i < count; ++i) {
      progress.Add();
    }
    var completeCount = 0;
    progress.OnComplete += (_, _) => Interlocked.Increment(ref completeCount);

    Parallel.For(0,
                 count,
                 i => {
                   progress[i].ReportProgress(0.25f);
                   progress[i].ReportProgress(0.75f);
                   progress[i].ReportCompletion();
                 });

    Assert.That(completeCount, Is.EqualTo(1));
  }
}
