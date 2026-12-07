using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;

using fin.data.indexable;
using fin.math.matrix.four;
using fin.model.accessor;
using fin.model.skeleton.boneTransformViews;

namespace fin.model.skeleton;

public enum BoneWeightTransformType {
  FOR_EXPORT_OR_CPU_PROJECTION,
  FOR_RENDERING,
}

public interface IVertexProjector {
  void ProjectVertexPosition(
      IReadOnlyVertex vertex,
      out Vector3 outPosition);

  void ProjectVertexPositionNormal<TVertexAccessor>(
      TVertexAccessor vertex,
      out Vector3 outPosition,
      out Vector3 outNormal)
      where TVertexAccessor : IVertexAccessor<TVertexAccessor>;

  void ProjectVertexPositionNormalTangent<TVertexAccessor>(
      TVertexAccessor vertex,
      out Vector3 outPosition,
      out Vector3 outNormal,
      out Vector4 outTangent)
      where TVertexAccessor : IVertexAccessor<TVertexAccessor>;

  void ProjectPosition(IReadOnlyBone bone, ref Vector3 xyz);

  void ProjectNormal(IReadOnlyBone bone, ref Vector3 xyz);
}

public interface IReadOnlyBoneTransformManager : IVertexProjector {
  (IReadOnlyBoneTransformManager, IReadOnlyBone)? Parent { get; }

  IReadOnlyFinMatrix4x4 GetWorldMatrix(IReadOnlyBone bone);
  IReadOnlyFinMatrix4x4 GetWorldMatrix(IReadOnlyBoneWeights bone);

  IReadOnlyFinMatrix4x4 GetInverseBindMatrix(IReadOnlyBone bone);
  IReadOnlyFinMatrix4x4 GetInverseBindMatrix(IReadOnlyBoneWeights boneWeights);

  IReadOnlyFinMatrix4x4 GetLocalToWorldMatrix(IReadOnlyBone bone);
}

public interface IBoneTransformManager : IReadOnlyBoneTransformManager {
  // TODO: Switch this to a thing that returns a projector instance
  void CalculateStaticMatricesForManualProjection(
      IReadOnlyModel model,
      bool forcePreproject = false);

  void CalculateStaticMatricesForRendering(IReadOnlyModel model);

  void CalculateMatrices(
      IReadOnlyBone rootBone,
      IReadOnlyList<IReadOnlyBoneWeights> boneWeightsList,
      ITargetedBoneTransformView? boneTransformView,
      BoneWeightTransformType boneWeightTransformType,
      in Matrix4x4 modelMatrix);
}

public sealed class BoneTransformManager : IBoneTransformManager {
  // TODO: This is going to be slow, can we put this somewhere else for O(1) access?
  private IndexableArray<IReadOnlyBone, IFinMatrix4x4> bonesToWorldMatrices_;

  private IndexableArray<IReadOnlyBone, IReadOnlyFinMatrix4x4>
      bonesToInverseWorldMatrices_;

  private IndexableArray<IReadOnlyBoneWeights, IFinMatrix4x4>
      boneWeightsToWorldMatrices_;

  private IndexableArray<IReadOnlyBoneWeights, IFinMatrix4x4>
      boneWeightsInverseMatrices_;

  private IndexableArray<IReadOnlyVertex, IReadOnlyFinMatrix4x4?>
      verticesToWorldMatrices_;

  public (IReadOnlyBoneTransformManager, IReadOnlyBone)? Parent { get; }
  public IReadOnlyFinMatrix4x4 ManagerMatrix { get; }

  public BoneTransformManager() {
    this.ManagerMatrix = FinMatrix4x4.IDENTITY;
  }

  public BoneTransformManager(
      (IReadOnlyBoneTransformManager, IReadOnlyBone) parent) {
    this.Parent = parent;
    var (parentManager, parentBone) = this.Parent.Value;
    this.ManagerMatrix = parentManager.GetWorldMatrix(parentBone);
  }

  private void InitDictionaries_(IReadOnlyModel model) {
    var boneCount = model.Skeleton.Bones.Count;
    this.bonesToWorldMatrices_ = new(boneCount);
    this.bonesToInverseWorldMatrices_ = new(boneCount);

    var boneWeightCount = model.Skin.BoneWeights.Count;
    this.boneWeightsToWorldMatrices_ = new(boneWeightCount);
    this.boneWeightsInverseMatrices_ = new(boneWeightCount);
  }

  private void InitModelVertices_(IReadOnlyModel model,
                                  bool forcePreproject = false) {
    var vertices = model.Skin.Vertices;
    this.verticesToWorldMatrices_ = new(vertices.Count);
    foreach (var vertex in vertices) {
      this.verticesToWorldMatrices_[vertex] =
          this.DetermineTransformMatrix_(vertex.BoneWeights, forcePreproject);
    }
  }

  public void CalculateStaticMatricesForManualProjection(
      IReadOnlyModel model,
      bool forcePreproject = false) {
    this.InitDictionaries_(model);
    this.CalculateMatrices(
        model.Skeleton.Root,
        model.Skin.BoneWeights,
        null,
        BoneWeightTransformType.FOR_EXPORT_OR_CPU_PROJECTION,
        Matrix4x4.Identity);
    this.InitModelVertices_(model, forcePreproject);
  }

  public void CalculateStaticMatricesForRendering(IReadOnlyModel model) {
    this.InitDictionaries_(model);
    this.CalculateMatrices(
        model.Skeleton.Root,
        model.Skin.BoneWeights,
        null,
        BoneWeightTransformType.FOR_RENDERING,
        Matrix4x4.Identity);
    this.InitModelVertices_(model);
  }

  private readonly List<(IReadOnlyBone, FinMatrix4x4, IReadOnlyFinMatrix4x4)>
      boneList_ = [];

  public void CalculateMatrices(
      IReadOnlyBone rootBone,
      IReadOnlyList<IReadOnlyBoneWeights> boneWeightsList,
      ITargetedBoneTransformView? boneTransformView,
      BoneWeightTransformType boneWeightTransformType,
      in Matrix4x4 modelMatrix) {
    var isFirstPass = boneTransformView == null;

    if (isFirstPass) {
      this.boneList_.Clear();

      var boneQueue = new Queue<(IReadOnlyBone, IReadOnlyFinMatrix4x4)>();
      boneQueue.Enqueue((rootBone, this.ManagerMatrix));
      while (boneQueue.Count > 0) {
        var (bone, parentBoneToWorldMatrix) = boneQueue.Dequeue();

        var boneToWorldMatrix = new FinMatrix4x4();
        this.bonesToWorldMatrices_[bone] = boneToWorldMatrix;

        this.boneList_.Add((bone, boneToWorldMatrix, parentBoneToWorldMatrix));

        foreach (var child in bone.Children) {
          boneQueue.Enqueue((child, boneToWorldMatrix));
        }
      }
    }

    foreach (var (bone, boneToWorldMatrix, parentBoneToWorldMatrix) in this
                 .boneList_) {
      var parentMatrix = parentBoneToWorldMatrix.Impl;
      if (bone.IgnoreParentScale) {
        parentMatrix = parentMatrix.FilterTrs(true, true, false);
      }

      if (!isFirstPass) {
        boneTransformView.TargetBone(bone);
        boneToWorldMatrix.Impl = BoneTransformUtils.CalculateBoneToWorldMatrix(
            boneTransformView,
            in parentMatrix,
            in modelMatrix);
      } else {
        boneToWorldMatrix.Impl = parentMatrix;
        boneToWorldMatrix.MultiplyInPlace(bone.Transform.LocalMatrix);
        if (boneWeightTransformType == BoneWeightTransformType.FOR_RENDERING) {
          this.bonesToInverseWorldMatrices_[bone] =
              Matrix4x4.Invert(boneToWorldMatrix.Impl, out var inverse)
                  ? new FinMatrix4x4(inverse)
                  : FinMatrix4x4.IDENTITY;
        } else {
          this.bonesToInverseWorldMatrices_[bone]
              = boneToWorldMatrix.CloneAndInvert();
        }
      }
    }

    if (isFirstPass) {
      foreach (var boneWeights in boneWeightsList) {
        var boneWeightInverseMatrix = new FinMatrix4x4();
        this.boneWeightsInverseMatrices_[boneWeights] = boneWeightInverseMatrix;

        foreach (var boneWeight in boneWeights.Weights) {
          var bone = boneWeight.Bone;
          var weight = boneWeight.Weight;

          var inverseMatrix = boneWeight.InverseBindMatrix ??
                              this.bonesToInverseWorldMatrices_[bone];
          boneWeightInverseMatrix.AddInPlace(inverseMatrix.Impl * weight);
        }
      }
    }

    if (boneWeightTransformType ==
        BoneWeightTransformType.FOR_EXPORT_OR_CPU_PROJECTION ||
        isFirstPass) {
      foreach (var boneWeights in boneWeightsList) {
        var boneWeightMatrix = new FinMatrix4x4();
        this.boneWeightsToWorldMatrices_[boneWeights] = boneWeightMatrix;

        foreach (var boneWeight in boneWeights.Weights) {
          var bone = boneWeight.Bone;
          var weight = boneWeight.Weight;

          var inverseMatrix = boneWeight.InverseBindMatrix ??
                              this.bonesToInverseWorldMatrices_[bone];
          boneWeightMatrix.AddInPlace(
              (inverseMatrix.Impl * this.bonesToWorldMatrices_[bone].Impl) *
              weight);
        }
      }
    }
  }

  public IReadOnlyFinMatrix4x4 GetWorldMatrix(IReadOnlyBone bone)
    => this.bonesToWorldMatrices_[bone];

  public IReadOnlyFinMatrix4x4 GetWorldMatrix(IReadOnlyBoneWeights boneWeights)
    => this.boneWeightsToWorldMatrices_[boneWeights];

  public IReadOnlyFinMatrix4x4 GetInverseBindMatrix(IReadOnlyBone bone)
    => this.bonesToInverseWorldMatrices_[bone];

  public IReadOnlyFinMatrix4x4 GetInverseBindMatrix(
      IReadOnlyBoneWeights boneWeights)
    => this.boneWeightsInverseMatrices_[boneWeights];

  public IReadOnlyFinMatrix4x4 GetLocalToWorldMatrix(IReadOnlyBone bone)
    => this.bonesToWorldMatrices_[bone];

  public IReadOnlyFinMatrix4x4? GetTransformMatrix(IReadOnlyVertex vertex)
    => this.verticesToWorldMatrices_[vertex];

  private IReadOnlyFinMatrix4x4? DetermineTransformMatrix_(
      IReadOnlyBoneWeights? boneWeights,
      bool forcePreproject = false) {
    var weights = boneWeights?.Weights;
    var preproject =
        (boneWeights?.VertexSpace != VertexSpace.RELATIVE_TO_WORLD ||
         forcePreproject) &&
        weights?.Count > 0;

    if (!preproject) {
      return null;
    }

    return this.boneWeightsToWorldMatrices_[boneWeights!];
  }

  public void ProjectVertexPosition(
      IReadOnlyVertex vertex,
      out Vector3 outPosition) {
    outPosition = vertex.LocalPosition;

    var finTransformMatrix = this.GetTransformMatrix(vertex);
    if (finTransformMatrix == null) {
      return;
    }

    var transformMatrix = finTransformMatrix.Impl;
    ProjectionUtil.ProjectPosition(transformMatrix, ref outPosition);
  }

  public void ProjectVertexPositionNormal<TVertexAccessor>(
      TVertexAccessor vertex,
      out Vector3 outPosition,
      out Vector3 outNormal)
      where TVertexAccessor : IVertexAccessor<TVertexAccessor> {
    outPosition = vertex.LocalPosition;

    outNormal = vertex.LocalNormal.GetValueOrDefault();

    var finTransformMatrix = this.GetTransformMatrix(vertex);
    if (finTransformMatrix == null || finTransformMatrix.Impl.IsIdentity) {
      return;
    }

    var transformMatrix = finTransformMatrix.Impl;
    ProjectionUtil.ProjectPosition(transformMatrix, ref outPosition);
    if (vertex.LocalNormal.HasValue) {
      ProjectionUtil.ProjectNormal(transformMatrix, ref outNormal);
    }
  }

  public void ProjectVertexPositionNormalTangent<TVertexAccessor>(
      TVertexAccessor vertex,
      out Vector3 outPosition,
      out Vector3 outNormal,
      out Vector4 outTangent)
      where TVertexAccessor : IVertexAccessor<TVertexAccessor> {
    outPosition = vertex.LocalPosition;

    outNormal = vertex.LocalNormal.GetValueOrDefault();
    outTangent = vertex.LocalTangent.GetValueOrDefault();

    var finTransformMatrix = this.GetTransformMatrix(vertex);
    if (finTransformMatrix == null || finTransformMatrix.Impl.IsIdentity) {
      return;
    }

    var transformMatrix = finTransformMatrix.Impl;
    ProjectionUtil.ProjectPosition(transformMatrix, ref outPosition);
    if (vertex.LocalNormal.HasValue) {
      ProjectionUtil.ProjectNormal(transformMatrix, ref outNormal);
    }

    if (vertex.LocalTangent.HasValue) {
      ProjectionUtil.ProjectTangent(transformMatrix, ref outTangent);
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ProjectPosition(IReadOnlyBone bone, ref Vector3 xyz)
    => ProjectionUtil.ProjectPosition(this.GetWorldMatrix(bone).Impl,
                                      ref xyz);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void UnprojectPosition(IReadOnlyBone bone, ref Vector3 xyz) {
    Matrix4x4.Invert(this.GetWorldMatrix(bone).Impl, out var inverted);
    ProjectionUtil.ProjectPosition(inverted, ref xyz);
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ProjectNormal(IReadOnlyBone bone, ref Vector3 xyz)
    => ProjectionUtil.ProjectNormal(this.GetWorldMatrix(bone).Impl, ref xyz);
}