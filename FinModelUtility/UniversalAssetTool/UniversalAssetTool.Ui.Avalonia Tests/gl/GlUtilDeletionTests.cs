using fin.ui.rendering.gl;

using Assert = NUnit.Framework.Assert;

namespace uni.ui.avalonia.gl;

[NonParallelizable]
public sealed class GlUtilDeletionTests {
  [Test]
  public void TestRunsImmediatelyOnOwningContext() {
    var ctx = new object();
    try {
      GlUtil.SwitchContext(ctx);
      var ownerState = GlUtil.CurrentState;

      var ranCount = 0;
      var ranThreadId = -1;
      GlUtil.RunOrEnqueueGlDeletion(ownerState, () => {
        ranCount++;
        ranThreadId = Environment.CurrentManagedThreadId;
      });

      Assert.That(ranCount, Is.EqualTo(1));
      Assert.That(ranThreadId, Is.EqualTo(Environment.CurrentManagedThreadId));
    } finally {
      GlUtil.ClearCurrentThreadContext();
    }
  }

  [Test]
  public void TestDefersWhenCalledOffThreadUntilOwningContextDrains() {
    var ctx = new object();
    var glThreadId = Environment.CurrentManagedThreadId;
    try {
      GlUtil.SwitchContext(ctx);
      var ownerState = GlUtil.CurrentState;

      var ranCount = 0;
      var ranThreadId = -1;
      Task.Run(() => GlUtil.RunOrEnqueueGlDeletion(ownerState, () => {
        ranCount++;
        ranThreadId = Environment.CurrentManagedThreadId;
      })).GetAwaiter().GetResult();

      Assert.That(ranCount, Is.EqualTo(0));

      GlUtil.DrainPendingDeletions();

      Assert.That(ranCount, Is.EqualTo(1));
      Assert.That(ranThreadId, Is.EqualTo(glThreadId));
    } finally {
      GlUtil.ClearCurrentThreadContext();
    }
  }

  [Test]
  public void TestDefersAcrossDifferentContextsUntilMatchingContextActive() {
    var ctxA = new object();
    var ctxB = new object();
    try {
      GlUtil.SwitchContext(ctxA);
      var ownerA = GlUtil.CurrentState;

      GlUtil.SwitchContext(ctxB);

      var ranCount = 0;
      GlUtil.RunOrEnqueueGlDeletion(ownerA, () => ranCount++);
      Assert.That(ranCount, Is.EqualTo(0));

      GlUtil.DrainPendingDeletions();
      Assert.That(ranCount, Is.EqualTo(0));

      GlUtil.SwitchContext(ctxA);
      Assert.That(ranCount, Is.EqualTo(1));
    } finally {
      GlUtil.ClearCurrentThreadContext();
    }
  }
}

