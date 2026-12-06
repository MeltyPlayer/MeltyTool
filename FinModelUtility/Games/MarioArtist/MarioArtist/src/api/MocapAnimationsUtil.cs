using System.Numerics;

using CommunityToolkit.Diagnostics;

using f3dzex2.io;

using fin.animation.keyframes;
using fin.animation.types.quaternion;
using fin.animation.types.vector3;
using fin.data.lazy;
using fin.io;
using fin.math.matrix.four;
using fin.model;

using marioartist.schema.talent_studio;

using schema.binary;

namespace marioartist.api;

using BoneTuple = (IReadOnlyBone bone, Joint joint, int jointIndex);

public static class MocapAnimationsUtil {
  // From decomp, at 0x801978EC (ROM 0x0989D4)
  private static readonly short[] jointIndexByMocapIndexTrue_ = [
      -1, -1, -1, -1,
      -1, -1, -1, -1,
      -1, 0x12, -1, -1,
      -1, 0x1D, -1, 0x1E,
      -1, -1, -1, 0x1F,
      -1, -1, -1, 0x16,
      -1, 0x17, -1, -1,
      -1, 0x18, -1, -1,
      -1, 0x11, -1, -1,
      -1, 0xF, -1, -1,
      -1, 0x1A, -1, 0x1B,
      -1, -1, -1, 0x1C,
      -1, -1, -1, 0x13,
      -1, 0x14, -1, -1,
      -1, 0x15, -1, -1,
      -1,
  ];

  /*private static readonly JointIndex?[] jointIndexByMocapIndex_ = [
      null, null, null, null,
      null, null, null, null,
      null, JointIndex.UPPER_LEG_0, null, null,
      null, JointIndex.HAND_0, null, (JointIndex) 0x1E,
      null, null, null, (JointIndex) 0x1F,
      null, null, null, JointIndex.FOOT_0,
      null, JointIndex.FOOT_1, null, null,
      null, JointIndex.UPPER_ARM_1, null, null,
      null, JointIndex.HIP, null, null,
      // Slot 37 (0x0F in 0x801978EC / ROM 0x0989D4) maps to NECK so head rotation
      // inherits through NECK -> BODY_HEAD_ADAPTER -> HEAD_ROOT.
      null, JointIndex.NECK, null, null,
      null, JointIndex.FOREARM_0, null, JointIndex.FOREARM_1,
      null, null, null, JointIndex.HAND_1,
      null, null, null, JointIndex.UPPER_LEG_1,
      null, JointIndex.LOWER_LEG_0, null, null,
      null, JointIndex.LOWER_LEG_1, null, null,
      null,
  ];*/

  private static readonly JointIndex?[] jointIndexByMocapIndex_ = [
      null, null, null, null,
      null, null, null, null,
      null, JointIndex.HIP, null, null,
      null, JointIndex.UPPER_LEG_1, null, JointIndex.LOWER_LEG_1,
      null, null, null, JointIndex.FOOT_1,
      null, null, null, JointIndex.UPPER_LEG_0,
      null, JointIndex.LOWER_LEG_0, null, null,
      null, JointIndex.FOOT_0, null, null,
      null, JointIndex.TORSO, null, null,
      // Slot 37 (0x0F in 0x801978EC / ROM 0x0989D4) maps to NECK so head rotation
      // inherits through NECK -> BODY_HEAD_ADAPTER -> HEAD_ROOT.
      null, JointIndex.NECK, null, null,
      null, JointIndex.UPPER_ARM_1, null, JointIndex.FOREARM_1,
      null, null, null, JointIndex.HAND_1,
      null, null, null, JointIndex.UPPER_ARM_0,
      null, JointIndex.FOREARM_0, null, null,
      null, JointIndex.HAND_0, null, null,
      null,
  ];

  // From decomp, at 0x8022eef0
  private static readonly (uint nextSibling, uint firstChild)[]
      nextSiblingAndFirstChild_ = [
          // 0
          (0, 0),
          (0x0200fbd0, 0),
          (0, 0),
          (0x0200fc60, 0),
          (0, 0x0200fca8),
          // 5
          (0, 0x0200fcf0),
          (0, 0x0200fd38),
          (0x0200fd80, 0),
          (0, 0x0200fdc8),
          (0x0200fe10, 0),
          // 10
          (0, 0x0200fe58),
          (0, 0x0200fea0),
          (0, 0),
          (0x0200ff30, 0),
          (0, 0x0200ff78),
          // 15
          (0, 0x0200ffc0),
          (0, 0x02010008),
          (0x02010050, 0),
          (0, 0x02010098),
          (0x020100e0, 0),
          // 20
          (0, 0x02010128),
          (0x0200fee8, 0x02010170),
          (0, 0),
          (0x02010200, 0),
          (0, 0x02010248),
          // 25
          (0x020101b8, 0x02010290),
          (0, 0x020102d8),
          (0x02010320, 0),
          (0, 0x02010368),
          (0, 0x020103b0),
          // 30
          (0, 0),
          (0x02010440, 0),
          (0, 0x02010488),
          (0, 0x020104d0),
          (0, 0x02010518),
          // 35
          (0x02010560, 0),
          (0, 0x020105a8),
          (0x020105f0, 0),
          (0, 0x02010638),
          (0, 0x02010680),
          // 40
          (0, 0),
          (0x02010710, 0),
          (0, 0x02010758),
          (0, 0x020107a0),
          (0, 0x020107e8),
          // 45
          (0x02010830, 0),
          (0, 0x02010878),
          (0x020108c0, 0),
          (0, 0x02010908),
          (0x020106c8, 0x02010950),
          // 50
          (0, 0x02010998),
          (0x020109e0, 0),
          (0, 0x02010a28),
          (0x020103f8, 0x02010a70),
          (0x0200fc18, 0x02010ab8),
          // 55
          (0x02010b00, 0),
          (0x02010b48, 0),
          (0x02010b90, 0),
          (0x02010bd8, 0),
          (0x02010c20, 0),
          // 60
          (0, 0x02010c68)
      ];

  public static void TryToAddAnimations(
      IModel finModel,
      BoneTuple[] finBonesAndJoints,
      IReadOnlyTreeDirectory? animationsDirectory) {
    if (animationsDirectory == null) {
      return;
    }

    var mocapAnimationFiles = animationsDirectory
                              .AssertGetExistingSubdir("mocap")
                              .GetExistingFiles();

    foreach (var mocapAnimationFile in mocapAnimationFiles) {
      (string name, int animationOffset, bool extraFloat)[] animationNameAndOffsets
          = mocapAnimationFile.NameWithoutExtension switch {
              "001A8BA8" => [("1", 0x2d0c4, true)],
              "00A1F3B8" => [
                  ("Life", 0x12e44, true),
                  ("Dance", 0x15ce4, true),
                  ("Sports", 0x187c4, true),
                  ("Variety", 0x1b3bc, true)
              ],
              "00A42208" => [("1", 0x2318c, false)],
              "00A633E8" => [("1", 0x18c94, false)],
              "00A7A688" => [("1", 0x1d5e0, false)],
              "00A96AA8" => [("1", 0x1add0, false)],
              "00AB1158" => [("1", 0x1d01c, true)],
              "00ACD298" => [("1", 0x1c758, false)],
              "00AE74E8" => [("1", 0x1b86c, false)],
              "00B02198" => [("1", 0x18bb0, false)],
              "00B1B928" => [("1", 0x1b158, false)],
              "00B36A78" => [("1", 0x23730, true)],
              "00B55BB8" => [("1", 0x1b524, false)],
              "00B6F548" => [("1", 0x1ab9c, false)],
              "00B8A748" => [("1", 0x21364, true)],
              "00BA6E48" => [("1", 0x21fd8, false)],
              "00BC3228" => [("1", 0x19950, false)],
              "00BDF1C8" => [("1", 0x1b6cc, false)],
              "00BFAC08" => [("1", 0x19e48, true)],
              "00C140C8" => [("1", 0x1abfc, false)],
              "00C2DCC8" => [("1", 0x1a460, false)],
              "00C48208" => [("1", 0x1ef98, false)],
              "00C63E88" => [("1", 0x1da78, true)],
              "00C7CC88" => [("1", 0x247ec, false)],
              "00C9A138" => [("1", 0x185b4, false)],
              "00CB1C38" => [("1", 0x2013c, false)],
              "00CD0D38" => [("1", 0x256cc, true)],
              "00CEF618" => [("1", 0x1bccc, false)],
              "00D0D618" => [("1", 0x2f404, false)],
              "00D36478" => [("1", 0x19668, false)],
              "00F371E8" => [
                  ("1", 0x37f4, true),
                  ("2", 0x5738, true)
              ],
              _          => [],
          };

      using var br = mocapAnimationFile.OpenReadAsBinary(Endianness.BigEndian);

      var bones = new Dictionary<JointIndex, IReadOnlyBone>();
      var isFlippedByJoint = new Dictionary<JointIndex, bool>();
      foreach (var (bone, joint, index) in finBonesAndJoints) {
        bones[(JointIndex) index] = bone;
        isFlippedByJoint[(JointIndex) index] = joint.isFlipped;
      }

      // Scale root hip translation from the 458-unit template rig to this model's
      // rest hip height (cf. 0x801136BC / ROM 0x0147A4).
      // The game does NOT zero per-animation base Y or horizontal XZ (0x8011959C /
      // ROM 0x01A684 evaluates from node 0 as-is; 0x801199C0 / ROM 0x01AAA8 and
      // 0x8034AF94 / ROM 0x129FEC only align a resized character onto the clip's own
      // scaled minFootY via 0x80119780 / ROM 0x01A868 and joint-18 XZ via
      // 0x801198C0 / ROM 0x01A9A8), preserving scene elevations and stage XZ.
      var hipScale
          = (bones.TryGetValue(JointIndex.HIP, out var hipBone)
              ? hipBone.Transform.WorldMatrix.Translation.Y
              : 458f) /
            458f;

      foreach (var (name, animationOffset, extraFloat) in animationNameAndOffsets) {
        try {
          br.Position = animationOffset;

          var unkFloats = br.ReadSingles(extraFloat ? 8 : 7);
          var frameCount = br.ReadUInt32();

          // Segment will be random, we don't really care.
          br.ReadByte();
          br.AssertInt24(animationOffset);

          var unkCounts = br.ReadUInt32s(14);

          br.AssertUInt16((ushort) frameCount);

          // This is 0x3d for humanoid rigs; smaller counts are non-humanoid props.
          var jointCount = br.ReadUInt16();
          if (jointCount != 61) {
            continue;
          }

          var scaleValuesSegmentedAddress = br.ReadUInt32();
          var jointMocapScalesSegmentedAddress = br.ReadUInt32();
          var rotationValuesSegmentedAddress = br.ReadUInt32();
          var jointMocapRotationsSegmentedAddress = br.ReadUInt32();
          var translationValuesSegmentedAddress = br.ReadUInt32();
          var jointMocapTranslationsSegmentedAddress = br.ReadUInt32();

          IoUtils.SplitSegmentedAddress(
              scaleValuesSegmentedAddress,
              out _,
              out var scaleValuesOffset);
          IoUtils.SplitSegmentedAddress(
              rotationValuesSegmentedAddress,
              out _,
              out var rotationValuesOffset);
          IoUtils.SplitSegmentedAddress(
              translationValuesSegmentedAddress,
              out _,
              out var translationValuesOffset);
          IoUtils.SplitSegmentedAddress(
              jointMocapScalesSegmentedAddress,
              out _,
              out var jointMocapScalesOffset);
          IoUtils.SplitSegmentedAddress(
              jointMocapRotationsSegmentedAddress,
              out _,
              out var jointMocapRotationsOffset);
          IoUtils.SplitSegmentedAddress(
              jointMocapTranslationsSegmentedAddress,
              out _,
              out var jointMocapTranslationsOffset);

          var scaleValueSize = rotationValuesOffset - scaleValuesOffset;
          var rotationValueSize = translationValuesOffset - rotationValuesOffset;
          var translationValueSize = jointMocapScalesOffset - translationValuesOffset;
          var jointMocapScaleSize = jointMocapRotationsOffset - jointMocapScalesOffset;
          var jointMocapRotationSize = jointMocapTranslationsOffset - jointMocapRotationsOffset;
          var jointMocapTranslationSize = animationOffset - jointMocapTranslationsOffset;

          var actualScaleValueCount = scaleValueSize / 4;
          var actualRotationValueCount = rotationValueSize / 2;
          var actualTranslationValueCount = translationValueSize / 2;
          var actualJointMocapScaleCount = jointMocapScaleSize / 24;
          var actualJointMocapRotationCount = jointMocapRotationSize / 24;
          var actualJointMocapTranslationCount = jointMocapTranslationSize / 24;

          Guard.IsEqualTo(actualJointMocapScaleCount, jointCount);
          Guard.IsEqualTo(actualJointMocapRotationCount, jointCount);
          Guard.IsEqualTo(actualJointMocapTranslationCount, jointCount);

          br.Position = scaleValuesOffset;

          var scaleValues = br.ReadSingles(actualScaleValueCount);
          var rotationValues = br.ReadInt16s(actualRotationValueCount);
          var translationValues = br.ReadInt16s(actualTranslationValueCount);

          var jointMocapScales
              = br.ReadNews<JointMocapData>((int) actualJointMocapScaleCount);
          var jointMocapRotations
              = br.ReadNews<JointMocapData>(
                  (int) actualJointMocapRotationCount);
          var jointMocapTranslations
              = br.ReadNews<JointMocapData>((int) actualJointMocapTranslationCount);

          var finAnimation = finModel.AnimationManager.AddAnimation();
          finAnimation.Name
              = $"{mocapAnimationFile.NameWithoutExtension}_{name}";
          finAnimation.FrameCount = (int) frameCount;
          finAnimation.FrameRate = 30;

          var lazyBoneTracks = new LazyDictionary<JointIndex,
              (ICombinedVector3Keyframes<Keyframe<Vector3>>,
              ICombinedQuaternionKeyframes<Keyframe<Quaternion>>)>(jointId
                => {
              var boneTracks
                  = finAnimation.GetOrCreateBoneTracks(bones[jointId]);
              return (boneTracks.UseCombinedTranslationKeyframes(),
                      boneTracks.UseCombinedQuaternionKeyframes());
            });

          for (var f = 0; f < frameCount; ++f) {
            var globalMatrixByBone = new Dictionary<IReadOnlyBone, Matrix4x4>();

            var currentJointCount = jointCount;

            var mocapJointAnimationIndex = 0;
            PopulateGlobalMatricesRecursively_(
                60,
                ref currentJointCount,
                ref mocapJointAnimationIndex,
                f,
                Matrix4x4.Identity,
                Vector3.One,
                scaleValues,
                rotationValues,
                translationValues,
                jointMocapScales,
                jointMocapRotations,
                jointMocapTranslations,
                globalMatrixByBone,
                bones,
                isFlippedByJoint);

            Matrix4x4 GetAnimatedWorldMatrix(IReadOnlyBone? bone) {
              if (bone == null) {
                return Matrix4x4.Identity;
              }

              if (globalMatrixByBone.TryGetValue(bone, out var animated)) {
                return animated;
              }

              return bone.Transform.LocalMatrix *
                     GetAnimatedWorldMatrix(bone.Parent);
            }

            foreach (var (jointId, finBone) in bones) {
              if (!globalMatrixByBone.TryGetValue(finBone, out var matrix)) {
                continue;
              }

              if (finBone.Parent != null) {
                var parentMatrix = GetAnimatedWorldMatrix(finBone.Parent);
                matrix *= parentMatrix.AssertInvert();
              }

              matrix.AssertDecompose(out var translation, out var rotation, out _);

              var (translationTracks, rotationTracks) = lazyBoneTracks[jointId];
              if (jointId is JointIndex.HIP) {
                translationTracks.SetKeyframe(f, translation * hipScale);
              }
              rotationTracks.SetKeyframe(f, rotation);
            }
          }
        } catch (Exception e) {
          Console.Error.WriteLine(
              $"Failed to load animation {animationOffset.ToHexString()} in file {mocapAnimationFile.NameWithoutExtension}:\n{e}");
        }
      }
    }
  }

  private static T GetFrameValue_<T>(
      T[] values,
      uint frameCount,
      uint offset,
      int f)
    => f < frameCount
        ? values[offset + f]
        : values[offset + frameCount - 1];

  private static void PopulateGlobalMatricesRecursively_(
      int mocapJointOffset,
      ref ushort jointCount,
      ref int mocapJointAnimationIndex,
      int f,
      Matrix4x4 parentMatrix,
      Vector3 parentScale,
      float[] scaleValues,
      short[] rotationValues,
      short[] translationValues,
      JointMocapData[] jointMocapScales,
      JointMocapData[] jointMocapRotations,
      JointMocapData[] jointMocapTranslations,
      IDictionary<IReadOnlyBone, Matrix4x4> globalMatrixByBone,
      IReadOnlyDictionary<JointIndex, IReadOnlyBone> bones,
      IReadOnlyDictionary<JointIndex, bool> isFlippedByJoint) {
    // Based on decomp, at 0x80118FA4 (ROM 0x01A08C)
    var jointMocapScale = jointMocapScales[mocapJointAnimationIndex];
    var scale = new Vector3(
        GetFrameValue_(scaleValues,
                       jointMocapScale.XFrameCount,
                       jointMocapScale.XOffset,
                       f),
        GetFrameValue_(scaleValues,
                       jointMocapScale.YFrameCount,
                       jointMocapScale.YOffset,
                       f),
        GetFrameValue_(scaleValues,
                       jointMocapScale.ZFrameCount,
                       jointMocapScale.ZOffset,
                       f));

    var jointMocapRotation = jointMocapRotations[mocapJointAnimationIndex];
    var xRotationShort = GetFrameValue_(rotationValues,
                                        jointMocapRotation.XFrameCount,
                                        jointMocapRotation.XOffset,
                                        f);
    var yRotationShort = GetFrameValue_(rotationValues,
                                        jointMocapRotation.YFrameCount,
                                        jointMocapRotation.YOffset,
                                        f);
    var zRotationShort = GetFrameValue_(rotationValues,
                                        jointMocapRotation.ZFrameCount,
                                        jointMocapRotation.ZOffset,
                                        f);

    var jointMocapTranslation = jointMocapTranslations[mocapJointAnimationIndex];
    var xTranslationShort = GetFrameValue_(translationValues,
                                           jointMocapTranslation.XFrameCount,
                                           jointMocapTranslation.XOffset,
                                           f);
    var yTranslationShort = GetFrameValue_(translationValues,
                                           jointMocapTranslation.YFrameCount,
                                           jointMocapTranslation.YOffset,
                                           f);
    var zTranslationShort = GetFrameValue_(translationValues,
                                           jointMocapTranslation.ZFrameCount,
                                           jointMocapTranslation.ZOffset,
                                           f);

    var localMatrix = ConvertRadiansToRotationMatrix_(
        xRotationShort,
        yRotationShort,
        zRotationShort,
        xTranslationShort * parentScale.X,
        yTranslationShort * parentScale.Y,
        zTranslationShort * parentScale.Z);

    var nodeMatrix = localMatrix * parentMatrix;
    var nodeScale = parentScale * scale;

    var jointId = jointIndexByMocapIndex_[mocapJointAnimationIndex];
    if (jointId != null && (int) jointId <= 29) {
      var scaledMatrix = Matrix4x4.CreateScale(nodeScale) * nodeMatrix;
      if (isFlippedByJoint.GetValueOrDefault(jointId.Value)) {
        // Game pushes Diag(1, 1, -1) for flipped limbs (0x8011013C / ROM 0x011224,
        // 0x80110334 / ROM 0x01141C); TstltModelImporter bakes Scale(-1, 1, 1),
        // so the net FinModel orientation factor is Scale(-1, 1, -1) (a pure RotY(180°)).
        scaledMatrix = Matrix4x4.CreateScale(-1, 1, -1) * scaledMatrix;
      }

      globalMatrixByBone[bones[jointId.Value]] = scaledMatrix;
    }

    ++mocapJointAnimationIndex;
    --jointCount;

    if (jointCount == 0) {
      return;
    }

    var (nextSiblingSegmentedAddress, firstChildSegmentedAddress)
        = nextSiblingAndFirstChild_[mocapJointOffset];

    if (firstChildSegmentedAddress != 0) {
      var firstChildOffset
          = GetOffsetFromSegmentedAddress_(firstChildSegmentedAddress);
      PopulateGlobalMatricesRecursively_(
          firstChildOffset,
          ref jointCount,
          ref mocapJointAnimationIndex,
          f,
          nodeMatrix,
          nodeScale,
          scaleValues,
          rotationValues,
          translationValues,
          jointMocapScales,
          jointMocapRotations,
          jointMocapTranslations,
          globalMatrixByBone,
          bones,
          isFlippedByJoint);
    }

    if (jointCount == 0) {
      return;
    }

    if (nextSiblingSegmentedAddress != 0) {
      var nextSiblingOffset
          = GetOffsetFromSegmentedAddress_(nextSiblingSegmentedAddress);
      PopulateGlobalMatricesRecursively_(
          nextSiblingOffset,
          ref jointCount,
          ref mocapJointAnimationIndex,
          f,
          parentMatrix,
          parentScale,
          scaleValues,
          rotationValues,
          translationValues,
          jointMocapScales,
          jointMocapRotations,
          jointMocapTranslations,
          globalMatrixByBone,
          bones,
          isFlippedByJoint);
    }
  }

  public static int Truncate(short value) {
    var step1 = value << 0xc;
    var step2 = step1 >> 0x10;
    var step3 = step2;
    if (step3 < 0) {
      step3 += 0x1000;
    }

    return step3;
  }

  public static float ConvertShortToRadians(short value) {
    var iVar1 = Truncate(value);
    return iVar1 / 4096.0f * 2 * MathF.PI;
  }

  private static Matrix4x4 ConvertRadiansToRotationMatrix_(
      short xRotationValue,
      short yRotationValue,
      short zRotationValue,
      float xTranslation,
      float yTranslation,
      float zTranslation) {
    // From decomp: 0x80117DF4 (ROM 0x018EDC)

    var xRadians = ConvertShortToRadians(xRotationValue);
    var yRadians = ConvertShortToRadians(yRotationValue);
    var zRadians = ConvertShortToRadians(zRotationValue);

    var (fVar3, fVar4) = MathF.SinCos(xRadians);
    var (fVar5, fVar6) = MathF.SinCos(yRadians);
    var (fVar7, fVar8) = MathF.SinCos(zRadians);

    var matrix = new Matrix4x4 {
        [2, 0] = -fVar5,
        [0, 0] = fVar6 * fVar8,
        [1, 0] = fVar6 * fVar7,
        [0, 1] = fVar3 * fVar5 * fVar8 - fVar4 * fVar7,
        [1, 1] = fVar3 * fVar5 * fVar7 + fVar4 * fVar8,
        [2, 1] = fVar3 * fVar6,
        [0, 2] = fVar4 * fVar5 * fVar8 + fVar3 * fVar7,
        [2, 2] = fVar4 * fVar6,
        [1, 2] = fVar4 * fVar5 * fVar7 - fVar3 * fVar8,
        [0, 3] = xTranslation,
        [1, 3] = yTranslation,
        [2, 3] = zTranslation,
        [3, 3] = 1f
    };

    matrix = Matrix4x4.Transpose(matrix);

    return matrix;
  }

  private static int GetOffsetFromSegmentedAddress_(uint segmentedAddress) {
    var offset = segmentedAddress - 0x0200FB88;
    Guard.IsEqualTo(offset % 0x48, 0);
    var next = (int) (offset / 0x48) - 1;
    return next;
  }
}

[BinarySchema]
public partial struct JointMocapData : IBinaryConvertible {
  public uint XFrameCount { get; set; }
  public uint XOffset { get; set; }

  public uint YFrameCount { get; set; }
  public uint YOffset { get; set; }

  public uint ZFrameCount { get; set; }
  public uint ZOffset { get; set; }
}