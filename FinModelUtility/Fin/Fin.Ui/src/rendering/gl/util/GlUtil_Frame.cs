using fin.data.queues;
using fin.util.time;

using OpenTK.Graphics.OpenGL4;

namespace fin.ui.rendering.gl;

public partial record GlState {
  public GlFence? RequestedFenceForEndOfFrame { get; set; }

  public int RequestedFenceForEndOfFrameCount { get; set; }
}

public static partial class GlUtil {
  public static void MarkStartOfFrame() {
    FrameTime.MarkStartOfFrame();
    GlFence.CleanUpLostSyncs();
    DrainPendingDeletions();
  }

  public static void MarkEndOfFrame() {
    var requestedFenceForEndOfFrame = currentState_.RequestedFenceForEndOfFrame;
    if (requestedFenceForEndOfFrame != null) {
      for (var i = 0; i < currentState_.RequestedFenceForEndOfFrameCount; ++i) {
        requestedFenceForEndOfFrame.AddOwner();
      }

      requestedFenceForEndOfFrame.SubmitFenceSync();

      currentState_.RequestedFenceForEndOfFrameCount = 0;
      currentState_.RequestedFenceForEndOfFrame = null;
    }

    FrameTime.MarkEndOfFrameForFpsDisplay();
  }

  public static GlFence RequestFenceForEndOfFrame() {
    ++currentState_.RequestedFenceForEndOfFrameCount;
    return (currentState_.RequestedFenceForEndOfFrame
        ??= GlFence.RequestNewFence());
  }
}

public class GlFence {
  [ThreadStatic]
  private static Queue<GlFence>? freeFences_;

  private static Queue<GlFence> FreeFences_ => freeFences_ ??= new(3);

  public static GlFence RequestNewFence() {
    if (FreeFences_.TryDequeue(out var fence)) {
      return fence;
    }

    return new GlFence();
  }

  private GlFence() { }

  ~GlFence() {
    var sync = Interlocked.Exchange(ref this.impl_, 0);
    if (sync != 0) {
      GlUtil.RunOrEnqueueGlDeletion(this.ownerState_, () => GL.DeleteSync(sync));
    }
  }

  private static readonly FinQueue<nint> requestedSyncDeletions_ = new();

  public static void CleanUpLostSyncs() {
    while (requestedSyncDeletions_.TryDequeue(out var sync)) {
      GL.DeleteSync(sync);
    }
  }

  private nint impl_;
  private GlState? ownerState_;

  private int ownerCount_ = 0;

  public void SubmitFenceSync() {
    if (this.impl_ != 0) {
      GL.DeleteSync(this.impl_);
    }

    this.ownerState_ = GlUtil.CurrentState;
    this.isSync_ = false;
    this.impl_ = GL.FenceSync(
        SyncCondition.SyncGpuCommandsComplete,
        WaitSyncFlags.None);
    GL.Flush();
  }

  public void AddOwner() => Interlocked.Increment(ref this.ownerCount_);

  public void RemoveOwner() {
    if (Interlocked.Decrement(ref this.ownerCount_) <= 0) {
      var sync = Interlocked.Exchange(ref this.impl_, 0);
      var ownerState = this.ownerState_;
      if (sync != 0) {
        GlUtil.RunOrEnqueueGlDeletion(ownerState, () => GL.DeleteSync(sync));
      }

      this.isSync_ = false;
      this.ownerCount_ = 0;
      if (GlUtil.IsCurrentContext(ownerState)) {
        FreeFences_.Enqueue(this);
      }
    }
  }

  private bool isSync_;

  public WaitSyncStatus Sync() {
    if (this.isSync_) {
      return WaitSyncStatus.AlreadySignaled;
    }

    if (this.impl_ == 0) {
      return WaitSyncStatus.WaitFailed;
    }

    var status = GL.ClientWaitSync(
        this.impl_,
        ClientWaitSyncFlags.SyncFlushCommandsBit,
        (long) 1e9);

    if (status != WaitSyncStatus.TimeoutExpired) {
      this.isSync_ = true;
    }

    return status;
  }
}