using System.Numerics;

using fin.animation.keyframes;
using fin.animation.types.quaternion;
using fin.model;

using sysdolphin.schema;
using sysdolphin.schema.melee;

namespace sysdolphin.api;

internal static class MeleeDynamicsRestPoseHelper {
  public static void ApplyRestPoses(
      IReadOnlyList<JObj> jObjs,
      IReadOnlyDictionary<JObj, IReadOnlyBone> finBoneByJObj,
      IReadOnlyList<MeleeDynamicChain> chains,
      IModelAnimation finAnimation) {
    foreach (var chain in chains) {
      if (chain.BoneCount == 0 ||
          chain.RootBoneIndex < 0 ||
          chain.RootBoneIndex + chain.BoneCount > jObjs.Count ||
          chain.BoneParams.Count < chain.BoneCount) {
        continue;
      }

      var chainBones = ResolveChainBones_(jObjs, finBoneByJObj, chain);
      if (chainBones == null) {
        continue;
      }

      RestoreZeroedRestRotations_(chain, chainBones, finAnimation);
      AlignForwardPendulumsDownward_(chain, chainBones, finAnimation);
    }
  }

  private static IReadOnlyBone[]? ResolveChainBones_(
      IReadOnlyList<JObj> jObjs,
      IReadOnlyDictionary<JObj, IReadOnlyBone> finBoneByJObj,
      MeleeDynamicChain chain) {
    var bones = new IReadOnlyBone[chain.BoneCount];
    for (var k = 0; k < chain.BoneCount; k++) {
      var jObj = jObjs[chain.RootBoneIndex + k];
      if (!finBoneByJObj.TryGetValue(jObj, out var bone)) {
        return null;
      }
      bones[k] = bone;
    }
    return bones;
  }

  private static void RestoreZeroedRestRotations_(
      MeleeDynamicChain chain,
      IReadOnlyBone[] chainBones,
      IModelAnimation finAnimation) {
    var boneTrackByBone = finAnimation.BoneTracks.ToDictionary(t => t.Bone);

    for (var k = 0; k < chainBones.Length; k++) {
      var param = chain.BoneParams[k];
      if (param.RestRotationRadians.LengthSquared() <= 0.01f) {
        continue;
      }

      var bone = chainBones[k];
      if (bone.Transform.LocalRotation.W > 0.9999f) {
        continue;
      }

      if (!boneTrackByBone.TryGetValue(bone, out var tracks) ||
          tracks.Rotations == null) {
        continue;
      }

      if (IsConstantIdentity_(tracks.Rotations, finAnimation.FrameCount)) {
        var rotTrack = tracks.UseCombinedQuaternionKeyframes(1);
        rotTrack.SetKeyframe(0, bone.Transform.LocalRotation);
      }
    }
  }

  private static void AlignForwardPendulumsDownward_(
      MeleeDynamicChain chain,
      IReadOnlyBone[] chainBones,
      IModelAnimation finAnimation) {
    var rootParam = chain.BoneParams[0];
    if (rootParam.RotRigidity != 0f ||
        rootParam.RestRotationRadians != Vector3.Zero) {
      return;
    }

    var localAxes = ComputeLocalChainAxes_(chainBones);
    var tipIndex = chainBones.Length - 1;

    var bindTipDir = Vector3.TransformNormal(
        localAxes[tipIndex],
        GetChainWorldRotation_(chainBones, boneTrackByBone: null, frame: 0));
    if (bindTipDir.Y >= -0.7f) {
      return;
    }

    var boneTrackByBone = finAnimation.BoneTracks.ToDictionary(t => t.Bone);
    var animTipDir = Vector3.TransformNormal(
        localAxes[tipIndex],
        GetChainWorldRotation_(chainBones, boneTrackByBone, frame: 0));
    if (animTipDir.Y <= -0.6f) {
      return;
    }

    var rotTracks = new ICombinedQuaternionKeyframes<Keyframe<Quaternion>>[chainBones.Length];
    for (var k = 0; k < chainBones.Length; k++) {
      rotTracks[k] = finAnimation
                     .GetOrCreateBoneTracks(chainBones[k])
                     .UseCombinedQuaternionKeyframes();
    }

    var parentBone = chainBones[0].Parent;
    var lastFrame = Math.Max(0, finAnimation.FrameCount - 1);
    const int STEP = 4;

    for (var f = 0; f <= lastFrame; f += STEP) {
      SolveAndWriteFrame_(f);
    }
    if (lastFrame % STEP != 0) {
      SolveAndWriteFrame_(lastFrame);
    }

    void SolveAndWriteFrame_(int frame) {
      var parentWorldRot = parentBone != null
          ? GetBoneWorldRotation_(parentBone, boneTrackByBone, frame)
          : Matrix4x4.Identity;

      for (var k = 0; k < chainBones.Length; k++) {
        var invParent = Matrix4x4.Transpose(parentWorldRot);
        var desiredLocal = Vector3.Normalize(
            Vector3.TransformNormal(-Vector3.UnitY, invParent));
        var q = CreateClampedRotation_(
            localAxes[k],
            desiredLocal,
            chain.BoneParams[k].MaxAngle);
        rotTracks[k].SetKeyframe(frame, q);
        parentWorldRot = Matrix4x4.CreateFromQuaternion(q) * parentWorldRot;
      }
    }
  }

  private static bool IsConstantIdentity_(
      IQuaternionInterpolatable rotations,
      int frameCount) {
    var step = Math.Max(1, frameCount / 8);
    for (var f = 0; f < frameCount; f += step) {
      if (rotations.TryGetAtFrameWithBinarySearch(f, out var q) &&
          MathF.Abs(q.W) < 0.9999f) {
        return false;
      }
    }
    return !rotations.TryGetAtFrameWithBinarySearch(
               Math.Max(0, frameCount - 1),
               out var lastQ) ||
           MathF.Abs(lastQ.W) >= 0.9999f;
  }

  private static Vector3[] ComputeLocalChainAxes_(IReadOnlyBone[] chainBones) {
    var axes = new Vector3[chainBones.Length];
    var fallback = Vector3.UnitZ;
    for (var k = 0; k < chainBones.Length - 1; k++) {
      var childOffset = chainBones[k + 1].Transform.LocalTranslation;
      var axis = childOffset.LengthSquared() > 1e-6f
          ? Vector3.Normalize(childOffset)
          : fallback;
      axes[k] = axis;
      fallback = axis;
    }
    axes[^1] = fallback;
    return axes;
  }

  private static Matrix4x4 GetChainWorldRotation_(
      IReadOnlyBone[] chainBones,
      IReadOnlyDictionary<IReadOnlyBone, IBoneTracks>? boneTrackByBone,
      int frame)
    => GetBoneWorldRotation_(chainBones[^1], boneTrackByBone, frame);

  private static Matrix4x4 GetBoneWorldRotation_(
      IReadOnlyBone bone,
      IReadOnlyDictionary<IReadOnlyBone, IBoneTracks>? boneTrackByBone,
      float frame) {
    var stack = new Stack<IReadOnlyBone>();
    for (var cur = bone; cur != null; cur = cur.Parent) {
      stack.Push(cur);
    }

    var world = Matrix4x4.Identity;
    while (stack.Count > 0) {
      var cur = stack.Pop();
      var localRot = cur.Transform.LocalRotation;
      if (boneTrackByBone != null &&
          boneTrackByBone.TryGetValue(cur, out var tr) &&
          tr.Rotations != null &&
          tr.Rotations.TryGetAtFrameWithBinarySearch(frame, out var animRot)) {
        localRot = animRot;
      }
      world = Matrix4x4.CreateFromQuaternion(localRot) * world;
    }
    return world;
  }

  private static Quaternion CreateClampedRotation_(
      Vector3 fromDir,
      Vector3 toDir,
      float maxAngleRadians) {
    var dot = Math.Clamp(Vector3.Dot(fromDir, toDir), -1f, 1f);
    var angle = MathF.Acos(dot);
    if (angle < 1e-5f) {
      return Quaternion.Identity;
    }

    var axis = Vector3.Cross(fromDir, toDir);
    if (axis.LengthSquared() < 1e-8f) {
      // Nearly opposite directions: pick any orthogonal axis.
      axis = MathF.Abs(fromDir.X) < 0.9f ? Vector3.UnitX : Vector3.UnitY;
      axis = Vector3.Cross(fromDir, axis);
    }
    axis = Vector3.Normalize(axis);

    var clampedAngle = maxAngleRadians > 0f
        ? MathF.Min(angle, maxAngleRadians)
        : angle;
    return Quaternion.CreateFromAxisAngle(axis, clampedAngle);
  }
}
