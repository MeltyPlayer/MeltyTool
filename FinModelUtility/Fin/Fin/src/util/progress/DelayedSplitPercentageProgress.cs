using System;
using System.Collections.Generic;

namespace fin.util.progress;

public sealed class DelayedSplitPercentageProgress(int capacity = 0)
    : IPercentageProgress {
  private bool isComplete_;
  private readonly List<PercentageProgress> progresses_ = new(capacity);
  private readonly List<bool> eachIsComplete_ = [];

  public PercentageProgress this[int index] => this.progresses_[index];

  private readonly object updateLock_ = new();

  public PercentageProgress Add() {
    lock (this.updateLock_) {
      var currentIndex = this.progresses_.Count;

      var progress = new PercentageProgress();
      this.progresses_.Add(progress);
      this.eachIsComplete_.Add(false);

      progress.OnProgressChanged += (_, _) => this.ReportProgressChanged_();
      progress.OnComplete += (_, _) => this.ReportComplete_(currentIndex);

      return progress;
    }
  }

  private void ReportProgressChanged_() {
    float? progressToReport = null;
    lock (this.updateLock_) {
      if (this.isComplete_) {
        return;
      }

      progressToReport = this.ComputeTotalProgressLocked_();
    }

    if (progressToReport != null) {
      this.OnProgressChanged?.Invoke(this, progressToReport.Value);
    }
  }

  private void ReportComplete_(int index) {
    float? progressToReport = null;
    var completedNow = false;
    lock (this.updateLock_) {
      if (this.isComplete_) {
        return;
      }

      this.eachIsComplete_[index] = true;

      var allComplete = true;
      for (var i = 0; i < this.progresses_.Count; ++i) {
        if (!this.eachIsComplete_[i]) {
          allComplete = false;
          break;
        }
      }

      this.isComplete_ = allComplete;
      if (!this.isComplete_) {
        progressToReport = this.ComputeTotalProgressLocked_();
      } else {
        completedNow = true;
      }
    }

    if (completedNow) {
      this.OnComplete?.Invoke(this, EventArgs.Empty);
    } else if (progressToReport != null) {
      this.OnProgressChanged?.Invoke(this, progressToReport.Value);
    }
  }

  private float ComputeTotalProgressLocked_() {
    var totalProgress = 0f;
    for (var i = 0; i < this.progresses_.Count; ++i) {
      totalProgress += !this.eachIsComplete_[i] ? this.progresses_[i].Progress : 1;
    }

    var progress = totalProgress / this.progresses_.Count;
    this.Progress = progress;
    return progress;
  }

  public float Progress { get; private set; }
  public event EventHandler<float>? OnProgressChanged;
  public event EventHandler? OnComplete;
}