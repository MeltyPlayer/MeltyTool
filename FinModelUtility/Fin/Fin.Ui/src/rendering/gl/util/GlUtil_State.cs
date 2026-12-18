using System.Collections.Concurrent;

using fin.data.dictionaries;
using fin.model;

using OpenTK.Windowing.Common;
using OpenTK.Windowing.GraphicsLibraryFramework;

namespace fin.ui.rendering.gl;

public partial record GlState {
  public bool IsInitialized { get; set; }
  public IGraphicsContext? GraphicsContext { get; set; }
  internal object ContextKey { get; init; } = new();
  internal ConcurrentQueue<Action> PendingDeletions { get; } = new();
}

public static partial class GlUtil {
  private static readonly Lock STATE_LOCK_ = new();

  private static NullFriendlyDictionary<object?, GlState> stateByKey_ = new();

  [ThreadStatic]
  private static Stack<GlState>? stateStack_;

  [ThreadStatic]
  private static GlState? currentState_;

  [ThreadStatic]
  private static object? currentThreadContextKey_;

  private static readonly ConcurrentQueue<Action> orphanDeletions_ = new();

  public static GlState? CurrentState => currentState_;

  public static unsafe void SwitchContext(IGraphicsContext? context) {
    GlState state;
    lock (STATE_LOCK_) {
      if (!stateByKey_.TryGetValue(context, out state!)) {
        stateByKey_.Add(context, state = new GlState());
      }

      state.GraphicsContext = context;
    }

    currentState_ = state;
    if (context is { IsCurrent: false }) {
      context.MakeCurrent();
    }

    currentThreadContextKey_ = state.ContextKey;
    DrainPendingDeletions();
  }

  public static void SwitchContext(object? any) {
    GlState state;
    lock (STATE_LOCK_) {
      if (!stateByKey_.TryGetValue(any, out state!)) {
        stateByKey_.Add(any, state = new GlState());
      }
    }

    currentState_ = state;
    currentThreadContextKey_ = state.ContextKey;
    DrainPendingDeletions();
  }

  public static void ClearCurrentThreadContext() {
    currentThreadContextKey_ = null;
    currentState_ = null;
    stateStack_?.Clear();
  }

  public static bool IsCurrentContext(GlState? ownerState) {
    var threadKey = currentThreadContextKey_;
    if (threadKey == null) {
      return false;
    }

    if (ownerState == null) {
      return true;
    }

    if (!ReferenceEquals(threadKey, ownerState.ContextKey)) {
      return false;
    }

    return ownerState.GraphicsContext is not { IsCurrent: false };
  }

  public static void RunOrEnqueueGlDeletion(
      GlState? ownerState,
      Action deleteAction) {
    if (IsCurrentContext(ownerState)) {
      deleteAction();
      return;
    }

    if (ownerState != null) {
      ownerState.PendingDeletions.Enqueue(deleteAction);
    } else {
      orphanDeletions_.Enqueue(deleteAction);
    }
  }

  public static void DrainPendingDeletions() {
    var threadKey = currentThreadContextKey_;
    if (threadKey == null) {
      return;
    }

    while (orphanDeletions_.TryDequeue(out var orphanAction)) {
      orphanAction();
    }

    var state = currentState_;
    if (state != null &&
        ReferenceEquals(threadKey, state.ContextKey) &&
        state.GraphicsContext is not { IsCurrent: false }) {
      while (state.PendingDeletions.TryDequeue(out var action)) {
        action();
      }
    }
  }

  public static void PushState() {
    stateStack_ ??= new();
    stateStack_.Push(currentState_!);
    currentState_ = currentState_! with { };
  }

  public static void PopState() {
    var previousState = stateStack_!.Pop();
    ReapplyState_(previousState);
    currentState_ = previousState;
  }

  private static void ReapplyState_(GlState state) {
    SetBlendingSeparate(
        state.CurrentBlending.colorBlendEquation,
        state.CurrentBlending.colorSrcFactor,
        state.CurrentBlending.colorDstFactor,
        state.CurrentBlending.alphaBlendEquation,
        state.CurrentBlending.alphaSrcFactor,
        state.CurrentBlending.alphaDstFactor,
        state.CurrentBlending.logicOp);
    SetClearColor(state.ClearColor);
    SetCulling(state.CurrentCullingMode);
    SetDepth(state.DepthModeAndCompareType.Item1,
             state.DepthModeAndCompareType.Item2);
    SetPolygonOffset(state.IsDecal);
    SetFlipFaces(state.FlipFaces);

    for (var i = 0; i < state.CurrentSsboBufferBaseIdByIndex.Length; ++i) {
      BindSsboBufferBase(i, state.CurrentSsboBufferBaseIdByIndex[i]);
    }

    BindUboData(state.CurrentUboDataId);
    for (var i = 0; i < state.CurrentUboBufferBaseIdByIndex.Length; ++i) {
      BindUboBufferBase(i, state.CurrentUboBufferBaseIdByIndex[i]);
    }

    BindVao(state.CurrentVaoId);
    BindEbo(state.CurrentEboId);

    for (var i = 0; i < MaterialConstants.MAX_TEXTURES; ++i) {
      BindSampler(i, state.CurrentSamplerBindings[i]);
      BindTexture(i, state.CurrentTextureBindings[i]);
    }

    SetViewport(state.Viewport);
  }
}