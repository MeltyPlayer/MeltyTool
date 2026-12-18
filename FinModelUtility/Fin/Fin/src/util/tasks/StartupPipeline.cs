using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;

namespace fin.util.tasks;

public enum StartupPhase {
  BACKGROUND_PRE_UI,
  POST_WINDOW_OPENED,
}

/// <summary>
///   Represents a modular initialization step that can run idempotently in a
///   specific <see cref="StartupPhase"/> and be awaited or shared by dependent
///   tasks.
/// </summary>
public interface IStartupTask {
  string Name { get; }
  StartupPhase Phase { get; }
  Task Start();
}

/// <summary>
///   Modular registration unit allowing each layer/project to contribute its
///   own startup tasks without introducing upward dependencies.
/// </summary>
public interface IStartupModule {
  void RegisterTasks(StartupPipeline pipeline);
}

public abstract class BStartupTask<TResult> : IStartupTask {
  private readonly Lazy<Task<TResult>> lazyTask_;

  protected BStartupTask() {
    this.lazyTask_ = new Lazy<Task<TResult>>(
        () => FinTask.Run(this.ExecuteAsync),
        LazyThreadSafetyMode.ExecutionAndPublication);
  }

  public abstract string Name { get; }
  public virtual StartupPhase Phase => StartupPhase.BACKGROUND_PRE_UI;

  public bool IsStarted => this.lazyTask_.IsValueCreated;

  public Task<TResult> GetResultAsync() => this.lazyTask_.Value;

  public Task Start() => this.GetResultAsync();

  public bool TryGetCompletedResult([MaybeNullWhen(false)] out TResult result) {
    if (this.lazyTask_.IsValueCreated &&
        this.lazyTask_.Value is { IsCompletedSuccessfully: true } task) {
      result = task.Result;
      return true;
    }

    result = default;
    return false;
  }

  protected abstract Task<TResult> ExecuteAsync();
}

public abstract class BStartupTask : IStartupTask {
  private readonly Lazy<Task> lazyTask_;

  protected BStartupTask() {
    this.lazyTask_ = new Lazy<Task>(
        () => FinTask.Run(this.ExecuteAsync),
        LazyThreadSafetyMode.ExecutionAndPublication);
  }

  public abstract string Name { get; }
  public virtual StartupPhase Phase => StartupPhase.BACKGROUND_PRE_UI;

  public bool IsStarted => this.lazyTask_.IsValueCreated;

  public Task Start() => this.lazyTask_.Value;

  protected abstract Task ExecuteAsync();
}

/// <summary>
///   Coordinates parallel execution of modular startup tasks across phases.
/// </summary>
public sealed class StartupPipeline {
  public static StartupPipeline Instance { get; } = new();

  private readonly Lock lock_ = new();
  private readonly Dictionary<Type, IStartupTask> tasksByType_ = new();
  private readonly Dictionary<StartupPhase, List<IStartupTask>> tasksByPhase_ =
      new();
  private readonly HashSet<StartupPhase> startedPhases_ = [];

  public TTask Register<TTask>(TTask task) where TTask : class, IStartupTask {
    bool shouldStartImmediately;
    IStartupTask registeredTask;

    lock (this.lock_) {
      var type = task.GetType();
      if (this.tasksByType_.TryGetValue(type, out var existing)) {
        return (TTask) existing;
      }

      this.tasksByType_[type] = task;
      if (!this.tasksByPhase_.TryGetValue(task.Phase, out var phaseList)) {
        phaseList = [];
        this.tasksByPhase_[task.Phase] = phaseList;
      }
      phaseList.Add(task);

      registeredTask = task;
      shouldStartImmediately = this.startedPhases_.Contains(task.Phase);
    }

    if (shouldStartImmediately) {
      _ = registeredTask.Start();
    }

    return task;
  }

  public StartupPipeline RegisterModule(IStartupModule module) {
    module.RegisterTasks(this);
    return this;
  }

  public bool TryGet<TTask>([NotNullWhen(true)] out TTask? task)
      where TTask : class, IStartupTask {
    lock (this.lock_) {
      if (this.tasksByType_.TryGetValue(typeof(TTask), out var existing)) {
        task = (TTask) existing;
        return true;
      }
    }

    task = null;
    return false;
  }

  public TTask Get<TTask>() where TTask : class, IStartupTask
    => this.TryGet<TTask>(out var task)
        ? task
        : throw new InvalidOperationException(
            $"Startup task '{typeof(TTask).Name}' has not been registered.");

  public void StartPhase(StartupPhase phase) {
    IStartupTask[] tasksToStart;
    lock (this.lock_) {
      this.startedPhases_.Add(phase);
      tasksToStart = this.tasksByPhase_.TryGetValue(phase, out var phaseList)
          ? phaseList.ToArray()
          : [];
    }

    foreach (var task in tasksToStart) {
      _ = task.Start();
    }
  }

  public Task WaitForPhaseAsync(StartupPhase phase) {
    IStartupTask[] tasks;
    lock (this.lock_) {
      tasks = this.tasksByPhase_.TryGetValue(phase, out var phaseList)
          ? phaseList.ToArray()
          : [];
    }

    if (tasks.Length == 0) {
      return Task.CompletedTask;
    }

    var started = new Task[tasks.Length];
    for (var i = 0; i < tasks.Length; ++i) {
      started[i] = tasks[i].Start();
    }

    return Task.WhenAll(started);
  }
}

