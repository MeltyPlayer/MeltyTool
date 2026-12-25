using fin.animation;
using fin.animation.interpolation;
using fin.config;
using fin.math;
using fin.math.floats;
using fin.model;
using fin.model.skeleton;
using fin.model.skeleton.boneTransformViews;
using fin.model.skin;
using fin.model.util;
using fin.scene;
using fin.scene.components;
using fin.ui.rendering.gl.model;

namespace fin.ui.rendering.gl.scene;

public sealed class SimpleModelRenderComponent : IModelRenderComponent {
  private readonly IReadOnlyMesh[] meshes_;
  private readonly IModelRenderer modelRenderer_;
  private readonly MeshVisibilityDictionary meshVisibility_;
  private IReadOnlyBone? lastCheckedSelectedBone_;
  private bool isBoneSelected_;
  private bool hadOverrides_;

  private (IReadOnlyMesh, IAdvancingInterpolator<MeshDisplayState>)[]
      meshDisplayStateTuples_ = [];

  private StairStepAdvancingInterpolator<IReadOnlyMorphTarget>?
      morphTargetInterpolator_;

  private (IReadOnlyMorphTarget fromMorphTarget, IReadOnlyMorphTarget
    toMorphTarget, float fraction) appliedMorphTarget_;

  private bool needsToAlwaysUpdateMatrices_;

  public SimpleModelRenderComponent(IReadOnlyModel model) {
    this.Model = model;

    this.meshes_ = model.Skin.Meshes.ToArray();
    this.meshVisibility_ = new MeshVisibilityDictionary(model);

    this.SimpleBoneTransformView = new(model.Skeleton.Bones);

    this.BoneTransformManager = new BoneTransformManager();
    this.BoneTransformManager.CalculateStaticMatricesForManualProjection(
        this.Model,
        true);

    this.AnimationPlaybackManager = new FrameAdvancer {
        LoopPlayback = true,
    };

    this.Animation =
        DefaultAnimationSelector.SelectDefaultAnimation(this.Model);
    this.AnimationPlaybackManager.IsPlaying = true;

    this.TextureTransformManager = new TextureTransformManager();
    this.TextureSwapManager =
        new TextureSwapManager(model.MaterialManager.Textures);

    var hasMorphAnimations
        = model.AnimationManager.Animations
               .Any(animation => animation.MorphTrack != null);

    this.modelRenderer_ = hasMorphAnimations
        ? fin.ui.rendering.gl.model.ModelRenderer.CreateDynamic(model,
          this.BoneTransformManager,
          this.TextureTransformManager,
          this.TextureSwapManager)
        : fin.ui.rendering.gl.model.ModelRenderer.CreateStatic(model,
          this.BoneTransformManager,
          this.TextureTransformManager,
          this.TextureSwapManager);
    this.modelRenderer_.MeshVisibility = this.meshVisibility_;

    if (SceneTypeService.IsASingleModel) {
      this.SkeletonRenderer
          = new SkeletonRenderer(model, this.BoneTransformManager);

      // Only single models have per-mesh renderers, which hiding meshes
      // relies on.
      MeshVisibilityService.OnMeshVisibilityChanged
          += this.OnMeshVisibilityChanged_;
    }

    this.needsToAlwaysUpdateMatrices_
        = model.Skeleton.Bones.Any(b => b.FaceTowardsCameraType !=
                                        FaceTowardsCameraType.NONE);
  }

  private bool isDisposed_;

  ~SimpleModelRenderComponent() => this.ReleaseUnmanagedResources_();

  public void Dispose() {
    this.ReleaseUnmanagedResources_();
    GC.SuppressFinalize(this);
  }

  private void OnMeshVisibilityChanged_(IReadOnlyMesh mesh, bool isVisible) {
    // The service is global, so ignore meshes from other models.
    if (!this.meshes_.Contains(mesh)) {
      return;
    }

    this.meshVisibility_.SetUserVisibility(mesh, isVisible);
  }

  private void ReleaseUnmanagedResources_() {
    if (this.isDisposed_) {
      return;
    }

    this.isDisposed_ = true;
    MeshVisibilityService.OnMeshVisibilityChanged
        -= this.OnMeshVisibilityChanged_;
    this.SkeletonRenderer?.Dispose();
    this.modelRenderer_?.Dispose();
    this.TextureSwapManager?.Dispose();
  }

  public ISkeletonRenderer? SkeletonRenderer { get; }
  public IModelRenderer ModelRenderer => this.modelRenderer_;

  public void TickAnimatables() {
    var model = this.Model;
    var skeleton = model.Skeleton;

    var animation = this.Animation;
    var animationPlaybackManager = this.AnimationPlaybackManager;

    var hasAnyOverrides = this.SimpleBoneTransformView.HasAnyOverrides;
    if (animation != null ||
        this.needsToAlwaysUpdateMatrices_ ||
        // Need to update for one extra frame, if overrides were just cleared.
        this.hadOverrides_ ||
        hasAnyOverrides) {
      animationPlaybackManager.Tick();
      this.BoneTransformManager.CalculateMatrices(
          skeleton.Root,
          model.Skin.BoneWeights,
          this.SimpleBoneTransformView,
          BoneWeightTransformType.FOR_RENDERING,
          GlTransform.ModelMatrix);
    }

    this.hadOverrides_ = hasAnyOverrides;

    if (animation != null) {
      var frame = (float) animationPlaybackManager.Frame;
      this.ApplyMorphFrame_(frame);
      this.TextureTransformManager.CalculateMatrices(
          model.MaterialManager.Textures,
          (animation, frame));
      this.TextureSwapManager.UpdateCurrentFlipbookSwaps(
          (animation, frame));

      this.meshVisibility_.Reset();
      foreach (var (mesh, meshDisplayStateAdvancingInterpolator) in
               this.meshDisplayStateTuples_) {
        if (!meshDisplayStateAdvancingInterpolator.TryGetAtFrame(
                frame,
                out var displayState)) {
          continue;
        }

        this.meshVisibility_.SetLocalVisibility(
            mesh,
            displayState is not MeshDisplayState.HIDDEN);
      }
    } else {
      this.ApplyMorphFrame_(0);
      this.TextureTransformManager.CalculateMatrices(
          model.MaterialManager.Textures,
          null);
      this.TextureSwapManager.UpdateCurrentFlipbookSwaps(null);
    }
  }

  private void ApplyMorphFrame_(float frame) {
    IReadOnlyMorphTarget? fromMorphTarget = null;
    IReadOnlyMorphTarget? toMorphTarget = null;
    float fraction = 0;
    this.morphTargetInterpolator_?.TryGetPrecedingAndFollowingValues(
        frame,
        out fromMorphTarget,
        out toMorphTarget,
        out fraction);
    fromMorphTarget ??= this.Model.AnimationManager.DefaultMorphTarget;

    if (this.appliedMorphTarget_.fromMorphTarget == fromMorphTarget &&
        this.appliedMorphTarget_.toMorphTarget == toMorphTarget &&
        this.appliedMorphTarget_.fraction.IsRoughly(fraction)) {
      return;
    }

    this.appliedMorphTarget_ = (fromMorphTarget, toMorphTarget, fraction);

    if (toMorphTarget == null) {
      (this.modelRenderer_ as IDynamicModelRenderer)?.UpdateBuffer(fromMorphTarget);
    } else {
      (this.modelRenderer_ as IDynamicModelRenderer)?.UpdateBuffer(
        fromMorphTarget,
        toMorphTarget,
        fraction);
    }
  }

  public void Render(ISceneNodeInstance _) => this.Render();

  public void Render(bool allowUpdatingState = true) {
    if (allowUpdatingState) {
      this.TickAnimatables();
    }

    this.modelRenderer_.Render();

    this.UpdateSelectedBone_();
    if (FinConfig.ShowSkeleton || this.isBoneSelected_) {
      this.SkeletonRenderer?.Render();
    }
  }

  private void UpdateSelectedBone_() {
    if (this.SkeletonRenderer == null) {
      return;
    }

    var selectedBone = SelectedBoneService.SelectedBone;
    if (selectedBone == this.lastCheckedSelectedBone_) {
      return;
    }

    this.lastCheckedSelectedBone_ = selectedBone;
    this.isBoneSelected_ =
        selectedBone != null &&
        this.Model.Skeleton.Bones.Contains(selectedBone);
  }

  public IReadOnlyModel Model { get; }

  public IBoneTransformManager BoneTransformManager { get; }
  public SimpleBoneTransformView SimpleBoneTransformView { get; }
  public ITextureTransformManager TextureTransformManager { get; }
  public ITextureSwapManager TextureSwapManager { get; }

  public IReadOnlyModelAnimation? Animation {
    get;
    set {
      if (field == value) {
        return;
      }

      field = value;
      this.SimpleBoneTransformView.AnimatedBoneTransformView.Animation = value;

      var apm = this.AnimationPlaybackManager;

      apm.Frame = 0;
      apm.FrameRate = (int) (value?.FrameRate ?? 20);
      apm.TotalFrames = value?.FrameCount ?? 0;

      this.meshDisplayStateTuples_
          = value?
            .MeshTracks
            .Select(m
                        => (m.Mesh,
                            m.DisplayStates.GetAdvancingInterpolator()))
            .ToArray() ??
            [];
      this.morphTargetInterpolator_
        = value?.MorphTrack?.Keyframes.GetAdvancingInterpolator() as
          StairStepAdvancingInterpolator<IReadOnlyMorphTarget>;
    }
  }

  public IAnimationPlaybackManager AnimationPlaybackManager {
    get;
    set {
      field = value;
      this.SimpleBoneTransformView.AnimatedBoneTransformView.PlaybackManager
          = value;
    }
  }
}