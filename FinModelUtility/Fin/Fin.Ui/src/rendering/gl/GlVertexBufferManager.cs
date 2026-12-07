using fin.data;
using fin.model;
using fin.shaders.glsl;

using OpenTK.Graphics.OpenGL4;

namespace fin.ui.rendering.gl;

public partial interface IGlBufferManager : IDisposable {
  int VaoId { get; }
}

public interface IDynamicGlBufferManager : IGlBufferManager {
  void UpdateBuffer();
  void UpdateBuffer(IReadOnlyMorphTarget morphTarget);
  void UpdateBuffer(
    IReadOnlyMorphTarget fromMorphTarget,
    IReadOnlyMorphTarget toMorphTarget,
    float fraction);
}

public sealed partial class GlVertexBufferManager : IDynamicGlBufferManager {
  private readonly IReadOnlyModel model_;
  private readonly IModelRequirements modelRequirements_;
  private readonly BufferUsageHint bufferType_;
  private readonly bool hasBoneTransformManager_;
  private readonly VertexArrayObject vao_;

  public int VaoId => this.vao_.VaoId;

  public static IGlBufferManager CreateStatic(
      IReadOnlyModel model,
      IModelRequirements modelRequirements,
      bool hasBoneTransformManager = false)
    => new GlVertexBufferManager(model,
                                 modelRequirements,
                                 BufferUsageHint.StaticDraw,
                                 hasBoneTransformManager);

  public static IDynamicGlBufferManager CreateDynamic(
      IReadOnlyModel model,
      IModelRequirements modelRequirements,
      bool hasBoneTransformManager = false)
    => new GlVertexBufferManager(model,
                                 modelRequirements,
                                 BufferUsageHint.DynamicDraw,
                                 hasBoneTransformManager);

  /// <summary>
  ///   Returns bones whose vertices can stay in bone-local space (not baked
  ///   with the rest-pose world matrix) when <see cref="ModelRenderer"/> has
  ///   a <see cref="BoneTransformManager"/>. Skipping rest-pose baking prevents
  ///   32-bit float precision loss and singular inversion on bones with tiny
  ///   or zero rest scale (e.g. 1E-12 hidden parts in TTYD).
  /// </summary>
  internal static IReadOnlySet<IReadOnlyBone> GetUnbakedBoneSpaceBones(
      IReadOnlyModel model,
      bool hasBoneTransformManager) {
    if (!hasBoneTransformManager ||
        model.Skin.BonesUsedByVertices.Count == 0) {
      return new HashSet<IReadOnlyBone>();
    }

    var candidates = new HashSet<IReadOnlyBone>(model.Skin.BonesUsedByVertices);
    foreach (var boneWeights in model.Skin.BoneWeights) {
      var isIdentityLocalBone =
          boneWeights.VertexSpace == VertexSpace.RELATIVE_TO_BONE &&
          boneWeights.Weights.Count == 1 &&
          (boneWeights.Weights[0].InverseBindMatrix?.Impl.IsIdentity ?? false);
      if (!isIdentityLocalBone) {
        foreach (var w in boneWeights.Weights) {
          candidates.Remove(w.Bone);
        }
      }
    }

    return candidates;
  }

  private GlVertexBufferManager(IReadOnlyModel model,
                                IModelRequirements modelRequirements,
                                BufferUsageHint bufferType,
                                bool hasBoneTransformManager) {
    this.model_ = model;
    this.modelRequirements_ = modelRequirements;
    this.bufferType_ = bufferType;
    this.hasBoneTransformManager_ = hasBoneTransformManager;
    this.vao_ = vaoCache_.GetAndIncrement(
        (this.model_, this.modelRequirements_, bufferType,
         hasBoneTransformManager));
  }

  private bool isDisposed_;

  ~GlVertexBufferManager() => this.ReleaseUnmanagedResources_();

  public void Dispose() {
    this.ReleaseUnmanagedResources_();
    GC.SuppressFinalize(this);
  }

  private void ReleaseUnmanagedResources_() {
    if (this.isDisposed_) {
      return;
    }

    this.isDisposed_ = true;
    vaoCache_.DecrementAndMaybeDispose((this.model_,
                                        this.modelRequirements_,
                                        this.bufferType_,
                                        this.hasBoneTransformManager_));
  }

  private static ReferenceCountCacheDictionary<
          (IReadOnlyModel, IModelRequirements, BufferUsageHint, bool),
          VertexArrayObject>
      vaoCache_ = new(modelAndBufferType => new VertexArrayObject(
                          modelAndBufferType.Item1,
                          modelAndBufferType.Item2,
                          modelAndBufferType.Item3,
                          modelAndBufferType.Item4),
                      (_, vao) => vao.Dispose());

  public void UpdateBuffer() => this.vao_.UpdateBuffer();

  public void UpdateBuffer(IReadOnlyMorphTarget morphTarget)
    => this.vao_.UpdateBuffer(morphTarget);

  public void UpdateBuffer(
    IReadOnlyMorphTarget fromMorphTarget,
    IReadOnlyMorphTarget toMorphTarget,
    float fraction)
    => this.vao_.UpdateBuffer(fromMorphTarget, toMorphTarget, fraction);
}