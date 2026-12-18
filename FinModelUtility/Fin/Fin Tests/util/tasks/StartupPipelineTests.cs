using System;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using Assert = Microsoft.VisualStudio.TestTools.UnitTesting.Assert;

namespace fin.util.tasks;

public sealed class StartupPipelineTests {
  private sealed class CountingTask(
      string name,
      StartupPhase phase,
      int resultValue,
      Action? onRun = null)
      : BStartupTask<int> {
    private int runCount_;

    public int RunCount => Volatile.Read(ref this.runCount_);
    public override string Name => name;
    public override StartupPhase Phase => phase;

    protected override Task<int> ExecuteAsync() {
      Interlocked.Increment(ref this.runCount_);
      onRun?.Invoke();
      return Task.FromResult(resultValue);
    }
  }

  private sealed class LateTask(int resultValue) : BStartupTask<int> {
    public override string Name => "Late";
    protected override Task<int> ExecuteAsync() => Task.FromResult(resultValue);
  }

  private sealed class DependentTask(CountingTask upstream)
      : BStartupTask<int> {
    public override string Name => "Dependent";

    protected override async Task<int> ExecuteAsync() {
      var value = await upstream.GetResultAsync();
      return value + 10;
    }
  }

  private sealed class VoidTask : BStartupTask {
    public int RunCount;
    public override string Name => "Void";
    public override StartupPhase Phase => StartupPhase.POST_WINDOW_OPENED;

    protected override Task ExecuteAsync() {
      Interlocked.Increment(ref this.RunCount);
      return Task.CompletedTask;
    }
  }

  private sealed class FailingTask : BStartupTask {
    public override string Name => "Failing";

    protected override Task ExecuteAsync()
      => Task.FromException(new InvalidOperationException("boom"));
  }

  [Test]
  public async Task TestIdempotentExecutionAcrossConcurrentCalls() {
    var pipeline = new StartupPipeline();
    var task = pipeline.Register(
        new CountingTask("Count", StartupPhase.BACKGROUND_PRE_UI, 42));

    var duplicate = pipeline.Register(
        new CountingTask("Count", StartupPhase.BACKGROUND_PRE_UI, 99));
    Assert.AreSame(task, duplicate);

    var tasks = new Task<int>[8];
    for (var i = 0; i < tasks.Length; ++i) {
      tasks[i] = task.GetResultAsync();
    }

    var results = await Task.WhenAll(tasks);
    foreach (var result in results) {
      Assert.AreEqual(42, result);
    }
    Assert.AreEqual(1, task.RunCount);
    Assert.IsTrue(task.TryGetCompletedResult(out var completed));
    Assert.AreEqual(42, completed);
  }

  [Test]
  public async Task TestPhaseIsolationAndDependencies() {
    var pipeline = new StartupPipeline();
    var upstream = pipeline.Register(
        new CountingTask("Upstream", StartupPhase.BACKGROUND_PRE_UI, 7));
    var downstream = pipeline.Register(new DependentTask(upstream));
    var laterTask = pipeline.Register(new VoidTask());

    Assert.IsFalse(upstream.TryGetCompletedResult(out _));

    await pipeline.WaitForPhaseAsync(StartupPhase.BACKGROUND_PRE_UI);

    Assert.AreEqual(1, upstream.RunCount);
    Assert.AreEqual(17, await downstream.GetResultAsync());
    Assert.AreEqual(0, Volatile.Read(ref laterTask.RunCount));

    // Registering a task after its phase already started runs it right away.
    var lateTask = pipeline.Register(new LateTask(5));
    Assert.AreEqual(5, await lateTask.GetResultAsync());
  }

  [Test]
  public async Task TestVoidTaskAndFailureIsolation() {
    var pipeline = new StartupPipeline();
    var voidTask = pipeline.Register(new VoidTask());
    var failingTask = pipeline.Register(new FailingTask());

    pipeline.StartPhase(StartupPhase.POST_WINDOW_OPENED);
    await pipeline.WaitForPhaseAsync(StartupPhase.POST_WINDOW_OPENED);
    Assert.AreEqual(1, Volatile.Read(ref voidTask.RunCount));

    try {
      await failingTask.Start();
      Assert.Fail("Expected InvalidOperationException");
    } catch (InvalidOperationException ex) {
      Assert.AreEqual("boom", ex.Message);
    }
  }
}

