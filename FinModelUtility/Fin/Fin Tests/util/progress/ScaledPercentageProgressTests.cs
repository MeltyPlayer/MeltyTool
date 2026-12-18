using NUnit.Framework;

using Assert = NUnit.Framework.Assert;

namespace fin.util.progress;

public sealed class ScaledPercentageProgressTests {
  [Test]
  public void TestScaleMapsRangeWithoutCompletingOuterByDefault() {
    var outer = new PercentageProgress();
    var outerCompleted = 0;
    outer.OnComplete += (_, _) => ++outerCompleted;

    var stage1 = outer.Scale(0f, 0.8f);
    stage1.ReportProgress(0.5f);
    Assert.AreEqual(0.4f, outer.Progress, 1e-5f);

    stage1.ReportProgressAndCompletion();
    Assert.AreEqual(0.8f, outer.Progress, 1e-5f);
    Assert.AreEqual(0, outerCompleted);

    var stage2 = outer.Scale(0.8f, 1.0f, reportCompletionAtEnd: true);
    stage2.ReportProgress(0.5f);
    Assert.AreEqual(0.9f, outer.Progress, 1e-5f);

    stage2.ReportCompletion();
    Assert.AreEqual(1.0f, outer.Progress, 1e-5f);
    Assert.AreEqual(1, outerCompleted);
  }
}

