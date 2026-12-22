using System.Numerics;

using f3dzex2.io;

using fin.io;
using fin.math.matrix.four;
using fin.math.rotations;
using fin.model;
using fin.schema.vector;
using fin.util.io;

using marioartist.schema.talent_studio;

using schema.binary;

namespace marioartist.api;

using BoneTuple = (IReadOnlyBone bone, Joint joint, int jointIndex);

public static class PoseAnimationsUtil {
  private const uint SEGMENT_4_OFFSET_ = 0x1C0CD0;
  private const uint POSE_TABLE_OFFSET_ = 0x1DEAC4;
  private const int POSE_COUNT_ = 96;

  private const float MAX_ARM_REACH_ = 221.999f;
  private const float MAX_LEG_REACH_ = 351.999f;

  // Matches the game's 15-slot humanoid table at 0x80197114 (ROM 0x0981FC).
  private static readonly JointIndex[] slotJointIndices_ = [
      JointIndex.NECK,
      JointIndex.TORSO,
      JointIndex.HIP,
      JointIndex.UPPER_ARM_0,
      JointIndex.FOREARM_0,
      JointIndex.HAND_0,
      JointIndex.UPPER_LEG_0,
      JointIndex.LOWER_LEG_0,
      JointIndex.FOOT_0,
      JointIndex.UPPER_ARM_1,
      JointIndex.FOREARM_1,
      JointIndex.HAND_1,
      JointIndex.UPPER_LEG_1,
      JointIndex.LOWER_LEG_1,
      JointIndex.FOOT_1,
  ];

  // Maps internal solver part index (0..14) -> humanoid slot index (0..14).
  private static readonly int[] slotRemap_ = [
      1, 0, 3, 4, 5, 9, 10, 11, 6, 7, 8, 12, 13, 14, 2,
  ];

  // Pairs clamped before IK in 0x8013F0AC (ROM 0x040194; table at 0x801B49F0 / ROM 0x0B5AD8).
  private static readonly (int originIdx, int endIdx, float maxLen)[]
      boneClampPairs_ = [
          (0, 2, 120f),
          (2, 1, 100f),
          (2, 4, MAX_ARM_REACH_),
          (2, 5, MAX_ARM_REACH_),
          (0, 3, 50f),
          (3, 6, MAX_LEG_REACH_),
          (3, 7, MAX_LEG_REACH_),
      ];

  public static void TryToAddAnimations(
      IModel finModel,
      BoneTuple[] finBonesAndJoints,
      IReadOnlyTreeFile? romFile) {
    if (romFile == null) {
      return;
    }

    var bones = new IReadOnlyBone[15];
    var isFlipped = new bool[15];
    var slotByBone = new Dictionary<IReadOnlyBone, int>(15);
    for (var s = 0; s < 15; ++s) {
      var (bone, joint, _) = finBonesAndJoints[(int) slotJointIndices_[s]];
      bones[s] = bone;
      isFlipped[s] = joint.isFlipped;
      slotByBone[bone] = s;
    }

    var parentInfos = new BoneParentChainInfo[15];
    for (var s = 0; s < 15; ++s) {
      parentInfos[s] = BoneParentChainInfo.Resolve(bones[s].Parent, slotByBone);
    }

    var hipRestY = bones[2].Transform.WorldMatrix.Translation.Y;
    var hipScale = hipRestY / 400f;

    var rigKey = TstltRigKey.Create(
        Enumerable.Range(0, 15),
        bones,
        isFlipped,
        parentInfos);
    var cachedClips = cache_.GetOrCreate(
        romFile.FullPath,
        rigKey,
        () => SolveClips_(romFile, isFlipped, parentInfos));

    var finAnimationManager = finModel.AnimationManager;
    foreach (var clip in cachedClips) {
      var finAnimation = finAnimationManager.AddAnimation();
      finAnimation.Name = clip.Name;
      finAnimation.FrameCount = clip.FrameCount;
      finAnimation.FrameRate = 30;

      for (var s = 0; s < 15; ++s) {
        var boneTracks = finAnimation.GetOrCreateBoneTracks(bones[s]);
        if (s == 2) {
          boneTracks.UseDenseTranslationKeyframes(clip.HipTranslations, hipScale);
        }

        boneTracks.UseDenseQuaternionKeyframes(clip.RotationsBySlot[s]);
      }
    }
  }

  private static CachedPoseClip[] SolveClips_(
      IReadOnlyTreeFile romFile,
      bool[] isFlipped,
      BoneParentChainInfo[] parentInfos) {
    using var br = romFile.OpenReadAsBinary(Endianness.BigEndian);
    br.Position = POSE_TABLE_OFFSET_;

    var parsedClips = new List<ParsedPoseClip>(POSE_COUNT_);
    var cachedClips = new List<CachedPoseClip>(POSE_COUNT_);

    for (var i = 0; i < POSE_COUNT_; ++i) {
      var keyframeCount = br.ReadUInt16();
      var frameCount = br.ReadUInt16();

      var segmentedAddress0 = br.ReadUInt32();
      var segmentedAddress1 = br.ReadUInt32();
      var segmentedAddress2 = br.ReadUInt32();
      _ = br.ReadUInt32();

      if (keyframeCount == 0 || frameCount == 0) {
        continue;
      }

      var hipTranslations = new Vector3[frameCount];
      var rotationTracks = new Quaternion[15][];
      for (var s = 0; s < 15; ++s) {
        rotationTracks[s] = new Quaternion[frameCount];
      }

      IoUtils.SplitSegmentedAddress(segmentedAddress0, out _, out var offset0);
      IoUtils.SplitSegmentedAddress(segmentedAddress1, out _, out var offset1);
      IoUtils.SplitSegmentedAddress(segmentedAddress2, out _, out var offset2);

      var keyframeTimes = br.ScopedReadAt(SEGMENT_4_OFFSET_ + offset0,
                                       () => br.ReadUInt16s(keyframeCount));

      var p1Keyframes = br.ScopedReadAt(SEGMENT_4_OFFSET_ + offset1, () => {
        var arr = new float[keyframeCount][];
        for (var k = 0; k < keyframeCount; ++k) {
          var kf = new float[11];
          for (var c = 0; c < 11; ++c) {
            kf[c] = br.ReadInt16() * 0.1f;
          }
          arr[k] = kf;
        }
        return arr;
      });

      var p2Keyframes = br.ScopedReadAt(SEGMENT_4_OFFSET_ + offset2, () => {
        var arr = new Vector3[keyframeCount][];
        for (var k = 0; k < keyframeCount; ++k) {
          var kf = new Vector3[14];
          for (var c = 0; c < 14; ++c) {
            kf[c] = new Vector3(br.ReadInt16(), br.ReadInt16(), br.ReadInt16());
          }
          arr[k] = kf;
        }
        return arr;
      });

      parsedClips.Add(new ParsedPoseClip(
                          frameCount,
                          keyframeTimes,
                          p1Keyframes,
                          p2Keyframes));
      cachedClips.Add(new CachedPoseClip(
                          $"pose_{i}",
                          frameCount,
                          hipTranslations,
                          rotationTracks));
    }

    var flipMatrix = Matrix4x4.CreateScale(-1, 1, -1);

    Parallel.For(
        0,
        parsedClips.Count,
        () => new PoseScratch(),
        (c, loopState, scratch) => {
          var clip = parsedClips[c];
          var cached = cachedClips[c];
          var frameCount = clip.FrameCount;
          var p1 = scratch.P1;
          var p2 = scratch.P2;
          var partMatrices = scratch.PartMatrices;
          var globalMatrices = scratch.GlobalMatrices;
          var invParentMatrices = scratch.InvParentMatrices;
          var invParentFrameStamp = scratch.InvParentFrameStamp;

          for (var f = 0; f < frameCount; ++f) {
            var frameStamp = f + 1;

            InterpolatePoseFrame_(
                f,
                frameCount,
                clip.KeyframeTimes,
                clip.P1Keyframes,
                clip.P2Keyframes,
                p1,
                p2);

            SolvePoseFrameMatrices_(p1, p2, partMatrices);

            for (var p = 0; p < 15; ++p) {
              var m = partMatrices[p];
              if (p == 0) {
                m = TranslateRow0_(RotZ_(m, 90f), -134f);
              } else if (p == 1) {
                m = RotX_(RotZ_(RotY_(m, p1[0]), 90f), 90f);
              } else if (p == 14) {
                m = TranslateRow0_(RotZ_(m, -90f), -34f);
              } else if (p == 4) {
                // 0x801C5534 (ROM 0x0C661C) -> 0x80145060 (ROM 0x046148): left hand (p == 4) has no 180-deg X roll.
                m = RotZ_(m, -90f);
              } else if (p == 7) {
                // 0x801C5534 (ROM 0x0C661C) -> 0x80145074 (ROM 0x04615C): right hand (p == 7) applies 180-deg X roll.
                m = RotX_(RotZ_(m, -90f), 180f);
              } else if (p == 10 || p == 13) {
                m = RotY_(RotZ_(m, 180f), -90f);
              } else {
                m = RotX_(RotZ_(m, -90f), -90f);
              }

              var s = slotRemap_[p];
              if (isFlipped[s]) {
                // 0x8011013C (ROM 0x011224): mirrored limb X/Z flip in FinModel space.
                m = flipMatrix * m;
              }
              globalMatrices[s] = m;
            }

            for (var s = 0; s < 15; ++s) {
              var matrix = parentInfos[s].ToLocalMatrix(
                  globalMatrices[s],
                  globalMatrices,
                  invParentMatrices,
                  invParentFrameStamp,
                  frameStamp);

              matrix.AssertDecompose(out var translation, out var rotation, out _);

              if (s == 2) {
                cached.HipTranslations[f] = translation;
              }
              cached.RotationsBySlot[s][f] = rotation;
            }
          }

          return scratch;
        },
        _ => { });

    return [.. cachedClips];
  }

  private sealed record ParsedPoseClip(
      int FrameCount,
      ushort[] KeyframeTimes,
      float[][] P1Keyframes,
      Vector3[][] P2Keyframes);

  private sealed record CachedPoseClip(
      string Name,
      int FrameCount,
      Vector3[] HipTranslations,
      Quaternion[][] RotationsBySlot);

  private static readonly TstltAnimationCache<CachedPoseClip[]> cache_ = new();

  private sealed class PoseScratch {
    public readonly float[] P1 = new float[11];
    public readonly Vector3[] P2 = new Vector3[14];
    public readonly Matrix4x4[] PartMatrices = new Matrix4x4[15];
    public readonly Matrix4x4[] GlobalMatrices = new Matrix4x4[15];
    public readonly Matrix4x4[] InvParentMatrices = new Matrix4x4[15];
    public readonly int[] InvParentFrameStamp = new int[15];
  }

  private static void InterpolatePoseFrame_(
      int f,
      int frameCount,
      ushort[] keyframeTimes,
      float[][] p1Keyframes,
      Vector3[][] p2Keyframes,
      float[] p1Out,
      Vector3[] p2Out) {
    var kc = keyframeTimes.Length;
    if (kc == 1) {
      Array.Copy(p1Keyframes[0], p1Out, 11);
      Array.Copy(p2Keyframes[0], p2Out, 14);
      return;
    }

    var curr = kc - 1;
    var next = 0;
    var duration = keyframeTimes[0] + frameCount - keyframeTimes[curr];
    var delta = f < keyframeTimes[0]
        ? f + frameCount - keyframeTimes[curr]
        : f - keyframeTimes[curr];

    for (var k = 0; k < kc - 1; ++k) {
      if (f >= keyframeTimes[k] && f < keyframeTimes[k + 1]) {
        curr = k;
        next = k + 1;
        delta = f - keyframeTimes[k];
        duration = keyframeTimes[k + 1] - keyframeTimes[k];
        break;
      }
    }

    var u = duration <= 0 ? 0f : Math.Clamp((float) delta / duration, 0f, 1f);
    var halfAngle = u * MathF.PI * 0.5f;
    var w1 = 0.5f * (1f - MathF.Cos(u * MathF.PI));
    var d80 = Math.Max(1f, MathF.Truncate(duration * 0.8f + 0.5f));
    var w2 = u <= 0.8f
        ? 0.5f * (1f - MathF.Cos(Math.Clamp(delta / d80, 0f, 1f) * MathF.PI))
        : 1f;
    var sinHalf = MathF.Sin(halfAngle);
    var oneMinusCosHalf = 1f - MathF.Cos(halfAngle);
    var w3 = 0.4f * oneMinusCosHalf + 0.6f * sinHalf;
    var w4 = 0.7f * oneMinusCosHalf + 0.3f * sinHalf;
    var w5 = sinHalf;
    var w6Next = oneMinusCosHalf;

    var p1Curr = p1Keyframes[curr];
    var p1Next = p1Keyframes[next];
    for (var c = 0; c < 11; ++c) {
      var w = (c == 0 || c == 9 || c == 10) ? w1 : u;
      p1Out[c] = p1Curr[c] + (p1Next[c] - p1Curr[c]) * w;
    }

    var p2Curr = p2Keyframes[curr];
    var p2Next = p2Keyframes[next];

    var stepMode = 0;
    if (p2Curr[6].Y < 50f &&
        p2Curr[7].Y < 50f &&
        (p2Next[6].Y >= 50f || p2Next[7].Y >= 50f)) {
      stepMode = 1;
    } else if (p2Curr[6].Y >= 50f &&
               p2Curr[7].Y >= 50f &&
               (p2Next[6].Y < 50f || p2Next[7].Y < 50f)) {
      stepMode = 2;
    }

    for (var v = 0; v < 8; ++v) {
      var a = p2Curr[v];
      var b = p2Next[v];
      if (v == 6 || v == 7) {
        var dx = b.X - a.X;
        var dz = b.Z - a.Z;
        var w = dx * dx + dz * dz >= 900f ? w2 : w1;
        p2Out[v] = Vector3.Lerp(a, b, w);
      } else if (v == 4 || v == 5) {
        p2Out[v] = new Vector3(
            a.X + (b.X - a.X) * u,
            a.Y + (b.Y - a.Y) * w1,
            a.Z + (b.Z - a.Z) * u);
      } else if (v == 0 || v == 3) {
        var wy = stepMode == 1 ? w5 : stepMode == 2 ? w6Next : w4;
        p2Out[v] = new Vector3(
            a.X + (b.X - a.X) * w4,
            a.Y + (b.Y - a.Y) * wy,
            a.Z + (b.Z - a.Z) * w4);
      } else if (v == 2) {
        var wy = stepMode == 1 ? w5 : stepMode == 2 ? w6Next : w3;
        p2Out[v] = new Vector3(
            a.X + (b.X - a.X) * w3,
            a.Y + (b.Y - a.Y) * wy,
            a.Z + (b.Z - a.Z) * w3);
      } else {
        p2Out[v] = Vector3.Lerp(a, b, u);
      }
    }

    for (var v = 8; v < 14; ++v) {
      var w = (v == 12 || v == 13) ? w1 : u;
      p2Out[v] = Vector3.Lerp(p2Curr[v], p2Next[v], w);
    }
  }

  private static void ClampBoneLengths_(Vector3[] p2) {
    foreach (var (originIdx, endIdx, maxLen) in boneClampPairs_) {
      var delta = p2[endIdx] - p2[originIdx];
      var len = delta.Length();
      if (len > maxLen && len > 1e-6f) {
        p2[endIdx] = p2[originIdx] + delta * (maxLen / len);
      }
    }
  }

  // Based on decomp at 0x8013E800 (ROM 0x03F8E8).
  private static void SolvePoseFrameMatrices_(
      float[] p1,
      Vector3[] p2,
      Matrix4x4[] partMatrices) {
    ClampBoneLengths_(p2);

    var faTwist0 = p1[1];
    var handRot0 = p1[2];
    var faTwist1 = p1[3];
    var handRot1 = p1[4];
    var armSwivel0 = p1[5];
    var armSwivel1 = p1[6];
    var legSwivel0 = p1[7];
    var legSwivel1 = p1[8];
    var torsoTwist = p1[9];
    var hipTwist = p1[10];

    var (torsoSin, torsoCos) = MathF.SinCos(torsoTwist * FinTrig.DEG_2_RAD);
    var (hipSin, hipCos) = MathF.SinCos(hipTwist * FinTrig.DEG_2_RAD);

    var legPole0 = ComputePole_(
        p2[0] - p2[3],
        new Vector3(hipCos, 0, hipSin),
        p2[3],
        p2[3] - p2[6],
        p2[6],
        legSwivel0,
        isArm: false);
    var legPole1 = ComputePole_(
        p2[0] - p2[3],
        new Vector3(hipCos, 0, hipSin),
        p2[3],
        p2[3] - p2[7],
        p2[7],
        legSwivel1,
        isArm: false);

    var armPole0 = ComputePole_(
        p2[2] - p2[0],
        new Vector3(torsoCos, 0, torsoSin),
        p2[2],
        p2[2] - p2[4],
        p2[4],
        armSwivel0,
        isArm: true);
    var armPole1 = ComputePole_(
        p2[2] - p2[0],
        new Vector3(torsoCos, 0, torsoSin),
        p2[2],
        p2[2] - p2[5],
        p2[5],
        armSwivel1,
        isArm: true);

    p2[8] = SolveTwoBoneIk_(p2[2], p2[4], armPole0, isLeg: false);
    p2[9] = SolveTwoBoneIk_(p2[2], p2[5], armPole1, isLeg: false);
    p2[10] = SolveTwoBoneIk_(p2[3], p2[6], legPole0, isLeg: true);
    p2[11] = SolveTwoBoneIk_(p2[3], p2[7], legPole1, isLeg: true);

    var negTorsoRow1 = Vector3.Zero;
    var shoulderBase = Vector3.Zero;

    void BuildPartMatrix(int partIndex) {
      var m = Matrix4x4.Identity;
      if (partIndex == 8 || partIndex == 11) {
        var kneeIdx = partIndex == 8 ? 10 : 11;
        var footIdx = partIndex == 8 ? 6 : 7;
        var row1 = SafeNormalize_(p2[3] - p2[kneeIdx]);
        var d2 = MathF.Max(0.001f, (p2[3] - p2[footIdx]).LengthSquared());
        var mid = p2[3] + (p2[footIdx] - p2[3]) * ((10560f + d2) / (2f * d2));
        var row2 = SafeNormalize_(-(mid - p2[kneeIdx]));
        var row0 = SafeNormalize_(Vector3.Cross(row1, row2));
        row2 = SafeNormalize_(Vector3.Cross(row0, row1));
        m = FromBasis_(row0, row1, row2, p2[kneeIdx]);
      } else if (partIndex == 2 || partIndex == 5) {
        var elbowIdx = partIndex == 2 ? 8 : 9;
        var handIdx = partIndex == 2 ? 4 : 5;
        var row1 = SafeNormalize_(p2[2] - p2[elbowIdx]);
        var d2 = MathF.Max(0.001f, (p2[2] - p2[handIdx]).LengthSquared());
        var mid = p2[2] + (p2[handIdx] - p2[2]) * ((1776f + d2) / (2f * d2));
        var row2 = SafeNormalize_(mid - p2[elbowIdx]);
        var row0 = SafeNormalize_(Vector3.Cross(row1, row2));
        row2 = SafeNormalize_(Vector3.Cross(row0, row1));
        m = FromBasis_(row0, row1, row2, p2[elbowIdx]);
      } else if (partIndex == 0) {
        var hipRow0 = GetRow_(partMatrices[14], 0);
        var row1 = SafeNormalize_(p2[2] - p2[0]);
        var row2 = SafeNormalize_(Vector3.Cross(hipRow0, row1));
        var row0 = SafeNormalize_(Vector3.Cross(row1, row2));
        var mm = RotY_(FromBasis_(row0, row1, row2, Vector3.Zero),
                       hipTwist - torsoTwist);
        var mmRow1 = SafeNormalize_(GetRow_(mm, 1));
        row0 = SafeNormalize_(Vector3.Cross(mmRow1, GetRow_(mm, 2)));
        row2 = SafeNormalize_(Vector3.Cross(row0, mmRow1));
        m = FromBasis_(row0, mmRow1, row2, p2[2]);
      } else if (partIndex == 1) {
        var row1 = SafeNormalize_(p2[1] - p2[2]);
        var row2 = SafeNormalize_(Vector3.Cross(negTorsoRow1, row1));
        var row0 = SafeNormalize_(Vector3.Cross(row1, row2));
        row2 = SafeNormalize_(Vector3.Cross(row0, row1));
        m = FromBasis_(row0, row1, row2, p2[2]);
      } else if (partIndex == 14) {
        var row2 = new Vector3(-hipSin, 0, hipCos);
        var row1 = SafeNormalize_(p2[0] - p2[3]);
        var row0 = SafeNormalize_(Vector3.Cross(row1, row2));
        row2 = SafeNormalize_(Vector3.Cross(row0, row1));
        m = FromBasis_(row0, row1, row2, p2[3]);
      } else if (partIndex == 9 || partIndex == 12) {
        var thighIdx = partIndex == 9 ? 8 : 11;
        var footIdx = partIndex == 9 ? 6 : 7;
        var kneeIdx = partIndex == 9 ? 10 : 11;
        m = TranslateRow1_(NormBasis_(partMatrices[thighIdx]), -190.47f);
        var vToFoot = p2[footIdx] - p2[kneeIdx];
        var a22 = (p2[3] - p2[kneeIdx]).LengthSquared();
        var b22 = vToFoot.LengthSquared();
        var d22 = (p2[3] - p2[footIdx]).LengthSquared();
        var ang = AcosDeg_((d22 - a22 - b22) /
                           (-2f * MathF.Sqrt(a22) * MathF.Sqrt(b22)));
        if (ang > 0f) {
          ang -= 180f;
        }
        m = RotX_(m, -ang);
      } else if (partIndex == 10 || partIndex == 13) {
        var shinIdx = partIndex == 10 ? 9 : 12;
        var footIdx = partIndex == 10 ? 6 : 7;
        var kneeIdx = partIndex == 10 ? 10 : 11;
        m = TranslateRow1_(NormBasis_(partMatrices[shinIdx]), -162.897f);
        m = LevelFootMatrix_(m, p2[footIdx].Y, p2[kneeIdx].Y);
      } else if (partIndex == 3 || partIndex == 6) {
        var armIdx = partIndex == 3 ? 2 : 5;
        var elbowIdx = partIndex == 3 ? 8 : 9;
        var handIdx = partIndex == 3 ? 4 : 5;
        var faTwist = partIndex == 3 ? faTwist0 : faTwist1;
        m = TranslateRow1_(NormBasis_(partMatrices[armIdx]), -115f);
        var vToHand = p2[handIdx] - p2[elbowIdx];
        var a22 = (p2[2] - p2[elbowIdx]).LengthSquared();
        var b22 = vToHand.LengthSquared();
        var d22 = (p2[2] - p2[handIdx]).LengthSquared();
        var ang = AcosDeg_((d22 - a22 - b22) /
                           (-2f * MathF.Sqrt(a22) * MathF.Sqrt(b22)));
        if (ang > 0f) {
          ang -= 180f;
        }
        m = RotY_(RotX_(m, ang), faTwist * 0.3f);
      } else if (partIndex == 4 || partIndex == 7) {
        var faIdx = partIndex == 4 ? 3 : 6;
        var faTwist = partIndex == 4 ? faTwist0 : faTwist1;
        var handRot = partIndex == 4 ? handRot0 : handRot1;
        m = RotZ_(
            RotY_(TranslateRow1_(NormBasis_(partMatrices[faIdx]), -107f),
                  faTwist * 0.7f),
            handRot);
      }

      if (partIndex == 0) {
        var waistToChest = p2[2] - p2[0];
        shoulderBase = p2[0] + waistToChest + SafeNormalize_(waistToChest) * 15f;
        m.M41 = shoulderBase.X;
        m.M42 = shoulderBase.Y;
        m.M43 = shoulderBase.Z;
      } else if (partIndex == 1) {
        var r1 = GetRow_(partMatrices[0], 1);
        var r2 = GetRow_(partMatrices[0], 2);
        var tr = shoulderBase + r1 * -5f + r2 * -12.66f;
        m.M41 = tr.X;
        m.M42 = tr.Y;
        m.M43 = tr.Z;
      } else if (partIndex == 2 || partIndex == 5) {
        var sgn = partIndex == 5 ? -1f : 1f;
        var r0 = GetRow_(partMatrices[0], 0);
        var r1 = GetRow_(partMatrices[0], 1);
        var r2 = GetRow_(partMatrices[0], 2);
        var tr = shoulderBase + r0 * (61.236f * sgn) + r1 * -20f + r2 * -5.749f;
        m.M41 = tr.X;
        m.M42 = tr.Y;
        m.M43 = tr.Z;
      } else if (partIndex == 8 || partIndex == 11) {
        var sgn = partIndex == 11 ? -1f : 1f;
        var r0 = GetRow_(partMatrices[14], 0);
        var r1 = GetRow_(partMatrices[14], 1);
        var r2 = GetRow_(partMatrices[14], 2);
        var tr = partMatrices[14].Translation +
                 r0 * (30.8f * sgn) +
                 r1 * -32.5f +
                 r2 * 15.11f;
        m.M41 = tr.X;
        m.M42 = tr.Y;
        m.M43 = tr.Z;
      }

      partMatrices[partIndex] = m;
    }

    BuildPartMatrix(14);
    BuildPartMatrix(0);
    negTorsoRow1 = SafeNormalize_(-GetRow_(RotZ_(partMatrices[0], 90f), 1));
    BuildPartMatrix(1);
    for (var p = 2; p <= 13; ++p) {
      BuildPartMatrix(p);
    }
  }

  // Based on decomp at 0x80141508 (ROM 0x0425F0) and 0x80141D60 (ROM 0x042E48).
  private static Vector3 ComputePole_(
      Vector3 spineVec,
      Vector3 twistVec,
      Vector3 origin,
      Vector3 limbVec,
      Vector3 endPoint,
      float swivelDeg,
      bool isArm) {
    var f = SafeNormalize_(spineVec);
    var binorm = SafeNormalize_(Vector3.Cross(twistVec, f));
    var up = SafeNormalize_(Vector3.Cross(f, binorm));
    var dir2 = SafeNormalize_(limbVec);
    var bin2 = SafeNormalize_(Vector3.Cross(up, dir2));
    up = SafeNormalize_(Vector3.Cross(bin2, dir2));

    var m = RotY_(FromBasis_(up, dir2, bin2, origin), swivelDeg);
    var r1 = GetRow_(m, 1) * 200f;
    var r2 = GetRow_(m, 2) * 200f;
    Span<Vector3> candidates = [
        origin + r1 + r2,
        origin - r1 + r2,
        origin - r1 - r2,
        origin + r1 - r2,
    ];

    var best = 0;
    var bestDist = (endPoint - candidates[0]).LengthSquared();
    for (var c = 1; c < 4; ++c) {
      var dist = (endPoint - candidates[c]).LengthSquared();
      if (dist < bestDist) {
        bestDist = dist;
        best = c;
      }
    }

    return candidates[isArm
        ? (best == 3 ? 0 : best + 1)
        : (best == 0 ? 3 : best - 1)];
  }

  private static Vector3 SolveTwoBoneIk_(
      Vector3 pA,
      Vector3 pB,
      Vector3 pole,
      bool isLeg) {
    var c1 = isLeg ? 10560f : 1776f;
    var c2 = isLeg ? 36481f : 13225f;
    var fallback = isLeg ? 160f : 106f;

    var d2 = MathF.Max(0.001f, (pB - pA).LengthSquared());
    var t = (c1 + d2) / (2f * d2);
    var mid = pA + (pB - pA) * t;
    var r2 = c2 - (mid - pA).LengthSquared();
    var h = r2 <= 0f ? fallback : MathF.Sqrt(r2);

    var dir = SafeNormalize_(pB - pA);
    var perp = SafeNormalize_(pole - mid);
    var binorm = SafeNormalize_(Vector3.Cross(dir, perp));
    var ortho = SafeNormalize_(Vector3.Cross(dir, binorm));
    return mid - ortho * h;
  }

  private static float SearchBestFootLevelAngle_(
      Matrix4x4 m,
      bool useRotX,
      float startDeg,
      int coarseCount) {
    float EvalM22(float deg)
      => useRotX ? RotX_(m, deg).M22 : RotZ_(m, deg).M22;

    var bestDeg = 0f;
    var bestVy = float.NegativeInfinity;
    for (var k = 0; k < coarseCount; ++k) {
      var deg = startDeg + k * 10f;
      var vy = EvalM22(deg);
      if (vy > bestVy) {
        bestVy = vy;
        bestDeg = deg;
      }
    }

    var coarseBest = bestDeg;
    for (var k = -5; k <= 5; ++k) {
      var deg = coarseBest + k;
      var vy = EvalM22(deg);
      if (vy > bestVy) {
        bestVy = vy;
        bestDeg = deg;
      }
    }

    var fineBest = bestDeg;
    for (var k = -5; k <= 5; ++k) {
      var deg = fineBest + k * 0.1f;
      var vy = EvalM22(deg);
      if (vy > bestVy) {
        bestVy = vy;
        bestDeg = deg;
      }
    }

    return bestDeg;
  }

  private static Matrix4x4 LevelFootMatrix_(
      Matrix4x4 m,
      float footY,
      float kneeY) {
    // Pass 1 (0x801439B0..0x80143E88, ROM 0x044A98..0x044F70): ankle pitch toward leveled or 40-deg toe point.
    var tHeight1 = footY <= 40f
        ? 1f
        : footY >= 140f
            ? 0f
            : 1f - (footY - 40f) * 0.01f;
    var bestPitch = SearchBestFootLevelAngle_(m, useRotX: true, -80f, 13);
    m = RotX_(m, 40f * (1f - tHeight1) + bestPitch * tHeight1);

    // Pass 2 (0x80143E88..0x80144368, ROM 0x044F70..0x045450): ankle bank weighted by footY and |footY - kneeY|.
    var tHeight2 = footY <= 40f
        ? 1f
        : footY >= 80f
            ? 0f
            : 1f - (footY - 40f) * 0.025f;
    var dy = MathF.Abs(footY - kneeY);
    var tKneeY = dy >= 80f ? 1f : dy * 0.0125f;
    var rollWeight = tHeight2 * tKneeY;
    if (rollWeight > 0f) {
      var bestRoll = SearchBestFootLevelAngle_(m, useRotX: false, -50f, 11);
      m = RotZ_(m, bestRoll * rollWeight);
    }

    return m;
  }

  private static Matrix4x4 RotX_(Matrix4x4 m, float deg)
    => Matrix4x4.CreateRotationX(deg * FinTrig.DEG_2_RAD) * m;

  private static Matrix4x4 RotY_(Matrix4x4 m, float deg)
    => Matrix4x4.CreateRotationY(deg * FinTrig.DEG_2_RAD) * m;

  private static Matrix4x4 RotZ_(Matrix4x4 m, float deg)
    => Matrix4x4.CreateRotationZ(deg * FinTrig.DEG_2_RAD) * m;

  private static Matrix4x4 TranslateRow0_(Matrix4x4 m, float d) {
    m.M41 += m.M11 * d;
    m.M42 += m.M12 * d;
    m.M43 += m.M13 * d;
    return m;
  }

  private static Matrix4x4 TranslateRow1_(Matrix4x4 m, float d) {
    m.M41 += m.M21 * d;
    m.M42 += m.M22 * d;
    m.M43 += m.M23 * d;
    return m;
  }

  private static Vector3 SafeNormalize_(Vector3 v) {
    var len = v.Length();
    return len > 1e-6f ? v / len : Vector3.UnitY;
  }

  private static float AcosDeg_(float c)
    => float.IsNaN(c)
        ? 0f
        : MathF.Acos(Math.Clamp(c, -1f, 1f)) / FinTrig.DEG_2_RAD;

  private static Vector3 GetRow_(Matrix4x4 m, int r) => r switch {
      0 => new Vector3(m.M11, m.M12, m.M13),
      1 => new Vector3(m.M21, m.M22, m.M23),
      2 => new Vector3(m.M31, m.M32, m.M33),
      _ => new Vector3(m.M41, m.M42, m.M43),
  };

  private static Matrix4x4 NormBasis_(Matrix4x4 m) {
    var r0 = SafeNormalize_(GetRow_(m, 0));
    var r1 = SafeNormalize_(GetRow_(m, 1));
    var r2 = SafeNormalize_(GetRow_(m, 2));
    return FromBasis_(r0, r1, r2, m.Translation);
  }

  private static Matrix4x4 FromBasis_(
      Vector3 r0,
      Vector3 r1,
      Vector3 r2,
      Vector3 tr)
    => new(r0.X, r0.Y, r0.Z, 0,
           r1.X, r1.Y, r1.Z, 0,
           r2.X, r2.Y, r2.Z, 0,
           tr.X, tr.Y, tr.Z, 1);
}

/// <summary>
///   It would be too convenient if this matched the order of the bones in the
///   TSTLT file. Thankfully, the order here is totally different.
/// 
///   These rotations are weird. They're degrees * 10, and are generally
///   rotations around the x axis but sometimes the y axis (the hands).
/// </summary>
[BinarySchema]
public sealed partial class Pose1 : IBinaryConvertible {
  public short HeadRotation { get; set; }
  public short LeftForearmRotation { get; set; }
  public short LeftHandRotation { get; set; }
  public short RightForearmRotation { get; set; }
  public short RightHandRotation { get; set; }
  public short LeftUpperArmRotation { get; set; }
  public short RightUpperArmRotation { get; set; }
  public short LeftThighRotation { get; set; }
  public short RightThighRotation { get; set; }
  public short TorsoRotation { get; set; }
  public short HipRotation { get; set; }
}

/// <summary>
///   Seems to be positions for inverse kinematics.
///
///   The root is placed at the set position, and the other bones will try to
///   point towards whichever position is set for them.
/// 
///   Notably, when fiddling with these values in memory, some bones impact the
///   rotations of other bones.
///
///   First axis is right+/left-, second axis is up+/down-, third is towards
///   screen+/away from screen-.
/// 
///   Some of these have values set, but don't visibly affect anything when
///   changed.
/// </summary>
[BinarySchema]
public sealed partial class Pose2 : IBinaryConvertible {
  public Vector3s Root { get; } = new();
  public Vector3s Unk0 { get; } = new();

  // Impacts only the torso and up
  public Vector3s Torso { get; } = new();

  // Impacts torso as well
  public Vector3s Hip { get; } = new();

  public Vector3s Unk1 { get; } = new();
  public Vector3s Unk2 { get; } = new();
  public Vector3s Unk3 { get; } = new();
  public Vector3s Unk4 { get; } = new();
  public Vector3s Unk5 { get; } = new();
  public Vector3s Unk6 { get; } = new();
  public Vector3s Unk7 { get; } = new();
  public Vector3s Unk8 { get; } = new();

  // Impacts all of the left leg
  public Vector3s LeftFoot { get; } = new();

  // Impacts all of the right leg
  public Vector3s RightFoot { get; } = new();
}

/// <summary>
///   Seems to also be positions for inverse kinematics? Either that or
///   normals.
/// 
///   The reason why I wonder if this is normals is because the order and
///   signs of the axes are screwy compared to the other one.
/// 
///   First axis is is up+/down-, second is left+/right-, third is towards
///   screen+/away from screen-.
/// </summary>
[BinarySchema]
public sealed partial class Pose3 : IBinaryConvertible {
  public Vector3s Head { get; } = new();
  public Vector3s LeftHand { get; } = new();
  public Vector3s RightHand { get; } = new();
}

