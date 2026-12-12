using System;

using fin.model;
using fin.util.time;

namespace fin.animation;

public sealed class FrameAdvancer : IAnimationPlaybackManager {
  private readonly IStopwatch impl_ = new FrameStopwatch();

  public double SpeedMultiplier { get; set; } = 1;

  public double Frame {
    get;
    set {
      if (Math.Abs(value - field) < .0001) {
        return;
      }

      field = value;
      this.isDirty_ = true;
    }
  }

  public int TotalFrames { get; set; }
  public int FrameRate { get; set; }

  private bool isPlaying_ = false;
  private bool isDirty_ = false;

  public bool IsPlaying {
    get => this.isPlaying_;
    set {
      this.isPlaying_ = value;

      if (value) {
        this.impl_.Start();
      } else {
        this.impl_.Stop();
      }
    }
  }

  public bool LoopPlayback { get; set; }


  public void Tick() {
    if (this.IncrementTowardsNextFrame_()) {
      this.WrapAround_();
    }
    if (this.isDirty_) {
      this.OnUpdate.Invoke();
    }
  }

  public event Action OnUpdate = delegate { };


  public void Reset() {
    this.Frame = 0;
    this.TotalFrames = 0;

    this.isPlaying_ = false;
    this.impl_.Reset();
    this.OnUpdate.Invoke();
  }

  public void SetAnimation(IReadOnlyAnimation animation) {
    this.Frame = 0;
    this.FrameRate = (int) animation.FrameRate;
    this.TotalFrames = animation.FrameCount;
    this.OnUpdate.Invoke();
  }

  private bool IncrementTowardsNextFrame_() {
    if (!this.isPlaying_) {
      return false;
    }

    if (this.TotalFrames == 1) {
      this.Frame = 0;
      return false;
    }

    var elapsedSeconds = this.impl_.Elapsed.TotalSeconds;
    var elapsedFrames
        = elapsedSeconds * this.FrameRate * this.SpeedMultiplier;

    this.Frame += elapsedFrames;

    this.impl_.Restart();
    return true;
  }

  private void WrapAround_() {
    if (this.Frame < this.TotalFrames) {
      return;
    }

    if (this.LoopPlayback) {
      this.Frame %= this.TotalFrames;
    } else {
      this.IsPlaying = false;
      this.Frame = 0;
      this.impl_.Reset();
    }
  }
}