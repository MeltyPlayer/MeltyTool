using System;
using System.Threading;
using System.Threading.Tasks;

using fin.ui;
using fin.util.progress;
using fin.util.tasks;

using ReactiveUI;

namespace uni.ui.avalonia.common.progress;

public sealed class ValueFractionProgress
    : BViewModel, IMutablePercentageProgressValue<object> {
  private readonly Lock lock_ = new();
  private bool isComplete_;
  private float lastUiProgress_ = -1f;

  public float Progress {
    get;
    private set {
      this.RaiseAndSetIfChanged(ref field, value);
      this.Progress0To100 = 100 * value;
    }
  }

  public float Progress0To100 {
    get;
    private set => this.RaiseAndSetIfChanged(ref field, value);
  }

  public object? Value { get; private set; }

  public void ReportProgress(float progress) {
    progress = Math.Clamp(progress, 0f, 1f);

    bool shouldPublish;
    lock (this.lock_) {
      if (this.isComplete_ || progress <= this.Progress && this.lastUiProgress_ >= 0f) {
        return;
      }

      shouldPublish = this.lastUiProgress_ < 0f ||
                      progress - this.lastUiProgress_ >= 0.005f ||
                      progress >= 1f;
      if (!shouldPublish) {
        return;
      }

      this.lastUiProgress_ = progress;
      this.Progress = progress;
    }

    this.OnProgressChanged?.Invoke(this, progress);
  }

  public void ReportCompletion(object value) {
    lock (this.lock_) {
      if (this.isComplete_) {
        return;
      }

      this.isComplete_ = true;
      this.lastUiProgress_ = 1f;
      this.Progress = 1f;
      this.Value = value;
    }

    this.OnCompleteValue?.Invoke(this, value);
    this.OnComplete?.Invoke(this, EventArgs.Empty);

    this.RaisePropertyChanged(nameof(this.Value));
  }

  public event EventHandler<float>? OnProgressChanged;
  public event EventHandler<object>? OnCompleteValue;
  public event EventHandler? OnComplete;


  public static ValueFractionProgress FromTimer(
      float secondsToWait,
      object value) {
    var progress = new ValueFractionProgress();

    var start = DateTime.Now;

    FinTask.Run(async () => {
      DateTime current;
      double elapsedSeconds;
      do {
        current = DateTime.Now;
        elapsedSeconds = (current - start).TotalSeconds;
        progress.ReportProgress(
            Math.Clamp((float) (elapsedSeconds / secondsToWait), 0, 1));

        await Task.Delay(50);
      } while (elapsedSeconds < secondsToWait);

      progress.ReportCompletion("Hello world!");
    });

    return progress;
  }
}