using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;

using fin.math.matrix.four;
using fin.model;

namespace marioartist.api;

internal readonly record struct BoneParentChainInfo(
    bool HasParent,
    int AnimatedParentSlot,
    bool IsDirectAnimatedParent,
    Matrix4x4 StaticMatrix) {
  public static BoneParentChainInfo Resolve(
      IReadOnlyBone? parentBone,
      IReadOnlyDictionary<IReadOnlyBone, int> slotByBone) {
    if (parentBone == null) {
      return new BoneParentChainInfo(false, -1, false, Matrix4x4.Identity);
    }

    var prefix = Matrix4x4.Identity;
    var current = parentBone;
    while (current != null) {
      if (slotByBone.TryGetValue(current, out var animatedSlot)) {
        return new BoneParentChainInfo(
            true,
            animatedSlot,
            ReferenceEquals(current, parentBone),
            prefix);
      }

      prefix *= current.Transform.LocalMatrix;
      current = current.Parent;
    }

    return new BoneParentChainInfo(true, -1, false, prefix.AssertInvert());
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public Matrix4x4 ToLocalMatrix(
      in Matrix4x4 worldMatrix,
      Matrix4x4[] globalMatrices,
      Matrix4x4[] invParentMatrices,
      int[] invParentFrameStamp,
      int frameStamp) {
    if (!this.HasParent) {
      return worldMatrix;
    }

    if (this.AnimatedParentSlot < 0) {
      return worldMatrix * this.StaticMatrix;
    }

    if (this.IsDirectAnimatedParent) {
      var parentSlot = this.AnimatedParentSlot;
      if (invParentFrameStamp[parentSlot] != frameStamp) {
        invParentMatrices[parentSlot] =
            globalMatrices[parentSlot].AssertInvert();
        invParentFrameStamp[parentSlot] = frameStamp;
      }

      return worldMatrix * invParentMatrices[parentSlot];
    }

    var parentMatrix = this.StaticMatrix * globalMatrices[this.AnimatedParentSlot];
    return worldMatrix * parentMatrix.AssertInvert();
  }
}

