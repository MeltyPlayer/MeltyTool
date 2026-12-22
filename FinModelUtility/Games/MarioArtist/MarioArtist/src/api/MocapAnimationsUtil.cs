using System.Numerics;

using CommunityToolkit.Diagnostics;

using f3dzex2.io;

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

    var bones = new IReadOnlyBone?[30];
    var isFlipped = new bool[30];
    var slotByBone = new Dictionary<IReadOnlyBone, int>(30);
    foreach (var (bone, joint, index) in finBonesAndJoints) {
      if ((uint) index < 30u) {
        bones[index] = bone;
        isFlipped[index] = joint.isFlipped;
      }
    }

    foreach (var jointIndex in mappedJointIndices_) {
      var bone = bones[jointIndex];
      if (bone != null) {
        slotByBone[bone] = jointIndex;
      }
    }

    var parentInfos = new BoneParentChainInfo[30];
    foreach (var jointIndex in mappedJointIndices_) {
      parentInfos[jointIndex] =
          BoneParentChainInfo.Resolve(bones[jointIndex]?.Parent, slotByBone);
    }

    // Scale root hip translation from the 458-unit template rig to this model's
    // rest hip height (cf. 0x801136BC / ROM 0x0147A4).
    // The game does NOT zero per-animation base Y or horizontal XZ (0x8011959C /
    // ROM 0x01A684 evaluates from node 0 as-is; 0x801199C0 / ROM 0x01AAA8 and
    // 0x8034AF94 / ROM 0x129FEC only align a resized character onto the clip's own
    // scaled minFootY via 0x80119780 / ROM 0x01A868 and joint-18 XZ via
    // 0x801198C0 / ROM 0x01A9A8), preserving scene elevations and stage XZ.
    var hipBone = bones[(int) JointIndex.HIP];
    var hipScale
        = (hipBone != null
            ? hipBone.Transform.WorldMatrix.Translation.Y
            : 458f) /
          458f;

    var rigKey = TstltRigKey.Create(
        mappedJointIndices_,
        bones,
        isFlipped,
        parentInfos);
    var cachedClips = cache_.GetOrCreate(
        animationsDirectory.FullPath,
        rigKey,
        () => SolveClips_(
            animationsDirectory,
            bones,
            isFlipped,
            parentInfos));

    var finAnimationManager = finModel.AnimationManager;
    foreach (var clip in cachedClips) {
      var finAnimation = finAnimationManager.AddAnimation();
      finAnimation.Name = clip.Name;
      finAnimation.FrameCount = clip.FrameCount;
      finAnimation.FrameRate = 30;

      foreach (var jointIndex in mappedJointIndices_) {
        var bone = bones[jointIndex];
        if (bone == null) {
          continue;
        }

        var boneTracks = finAnimation.GetOrCreateBoneTracks(bone);
        if (jointIndex == (int) JointIndex.HIP && clip.HipTranslations != null) {
          boneTracks.UseDenseTranslationKeyframes(clip.HipTranslations, hipScale);
        }

        var rotFrames = clip.RotationsByJoint[jointIndex];
        if (rotFrames != null) {
          boneTracks.UseDenseQuaternionKeyframes(rotFrames);
        }
      }
    }
  }

  private static CachedMocapClip[] SolveClips_(
      IReadOnlyTreeDirectory animationsDirectory,
      IReadOnlyBone?[] bones,
      bool[] isFlipped,
      BoneParentChainInfo[] parentInfos) {
    var mocapAnimationFiles = animationsDirectory
                              .AssertGetExistingSubdir("mocap")
                              .GetExistingFiles();

    var parsedClips = new List<ParsedMocapClip>(36);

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

      if (animationNameAndOffsets.Length == 0) {
        continue;
      }

      using var br = mocapAnimationFile.OpenReadAsBinary(Endianness.BigEndian);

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

          parsedClips.Add(new ParsedMocapClip(
                              $"{mocapAnimationFile.NameWithoutExtension}_{name}",
                              (int) frameCount,
                              scaleValues,
                              rotationValues,
                              translationValues,
                              jointMocapScales,
                              jointMocapRotations,
                              jointMocapTranslations));
        } catch (Exception e) {
          Console.Error.WriteLine(
              $"Failed to load animation {animationOffset.ToHexString()} in file {mocapAnimationFile.NameWithoutExtension}:\n{e}");
        }
      }
    }

    if (parsedClips.Count == 0) {
      return [];
    }

    var hasHip = bones[(int) JointIndex.HIP] != null;
    var cachedClips = new CachedMocapClip[parsedClips.Count];
    for (var c = 0; c < parsedClips.Count; ++c) {
      var clip = parsedClips[c];
      var frameCount = clip.FrameCount;

      var hipTranslations = hasHip ? new Vector3[frameCount] : null;
      var rotationsByJoint = new Quaternion[30][];
      foreach (var jointIndex in mappedJointIndices_) {
        if (bones[jointIndex] != null) {
          rotationsByJoint[jointIndex] = new Quaternion[frameCount];
        }
      }

      cachedClips[c] = new CachedMocapClip(
          clip.Name,
          frameCount,
          hipTranslations,
          rotationsByJoint);
    }

    var flipMatrix = Matrix4x4.CreateScale(-1, 1, -1);

    Parallel.For(
        0,
        parsedClips.Count,
        () => new MocapScratch(),
        (c, loopState, scratch) => {
          var clip = parsedClips[c];
          var cached = cachedClips[c];
          var frameCount = clip.FrameCount;

          var stepNodeMatrices = scratch.StepNodeMatrices;
          var stepNodeScales = scratch.StepNodeScales;
          var globalMatrices = scratch.GlobalMatrices;
          var invParentMatrices = scratch.InvParentMatrices;
          var invParentFrameStamp = scratch.InvParentFrameStamp;

          for (var f = 0; f < frameCount; ++f) {
            var frameStamp = f + 1;

            for (var stepIdx = 0; stepIdx < traversalSteps_.Length; ++stepIdx) {
              var step = traversalSteps_[stepIdx];

              var parentMatrix = step.ParentStep < 0
                  ? Matrix4x4.Identity
                  : stepNodeMatrices[step.ParentStep];
              var parentScale = step.ParentStep < 0
                  ? Vector3.One
                  : stepNodeScales[step.ParentStep];

              var jointMocapScale = clip.JointMocapScales[stepIdx];
              var scale = new Vector3(
                  GetFrameValue_(clip.ScaleValues,
                                 jointMocapScale.XFrameCount,
                                 jointMocapScale.XOffset,
                                 f),
                  GetFrameValue_(clip.ScaleValues,
                                 jointMocapScale.YFrameCount,
                                 jointMocapScale.YOffset,
                                 f),
                  GetFrameValue_(clip.ScaleValues,
                                 jointMocapScale.ZFrameCount,
                                 jointMocapScale.ZOffset,
                                 f));

              var jointMocapRotation = clip.JointMocapRotations[stepIdx];
              var xRotationShort = GetFrameValue_(clip.RotationValues,
                                                  jointMocapRotation.XFrameCount,
                                                  jointMocapRotation.XOffset,
                                                  f);
              var yRotationShort = GetFrameValue_(clip.RotationValues,
                                                  jointMocapRotation.YFrameCount,
                                                  jointMocapRotation.YOffset,
                                                  f);
              var zRotationShort = GetFrameValue_(clip.RotationValues,
                                                  jointMocapRotation.ZFrameCount,
                                                  jointMocapRotation.ZOffset,
                                                  f);

              var jointMocapTranslation = clip.JointMocapTranslations[stepIdx];
              var xTranslationShort = GetFrameValue_(clip.TranslationValues,
                                                     jointMocapTranslation.XFrameCount,
                                                     jointMocapTranslation.XOffset,
                                                     f);
              var yTranslationShort = GetFrameValue_(clip.TranslationValues,
                                                     jointMocapTranslation.YFrameCount,
                                                     jointMocapTranslation.YOffset,
                                                     f);
              var zTranslationShort = GetFrameValue_(clip.TranslationValues,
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

              stepNodeMatrices[stepIdx] = nodeMatrix;
              stepNodeScales[stepIdx] = nodeScale;

              var finJointIndex = step.FinJointIndex;
              if (finJointIndex >= 0) {
                var scaledMatrix = Matrix4x4.CreateScale(nodeScale) * nodeMatrix;
                if (isFlipped[finJointIndex]) {
                  // Game pushes Diag(1, 1, -1) for flipped limbs (0x8011013C / ROM 0x011224,
                  // 0x80110334 / ROM 0x01141C); TstltModelImporter bakes Scale(-1, 1, 1),
                  // so the net FinModel orientation factor is Scale(-1, 1, -1) (a pure RotY(180°)).
                  scaledMatrix = flipMatrix * scaledMatrix;
                }

                globalMatrices[finJointIndex] = scaledMatrix;
              }
            }

            foreach (var jointIndex in mappedJointIndices_) {
              var rotFrames = cached.RotationsByJoint[jointIndex];
              if (rotFrames == null) {
                continue;
              }

              var localBoneMatrix = parentInfos[jointIndex].ToLocalMatrix(
                  globalMatrices[jointIndex],
                  globalMatrices,
                  invParentMatrices,
                  invParentFrameStamp,
                  frameStamp);

              localBoneMatrix.AssertDecompose(
                  out var translation,
                  out var rotation,
                  out _);

              if (jointIndex == (int) JointIndex.HIP &&
                  cached.HipTranslations != null) {
                cached.HipTranslations[f] = translation;
              }

              rotFrames[f] = rotation;
            }
          }

          return scratch;
        },
        _ => { });

    return cachedClips;
  }

  private static T GetFrameValue_<T>(
      T[] values,
      uint frameCount,
      uint offset,
      int f)
    => f < frameCount
        ? values[offset + f]
        : values[offset + frameCount - 1];

  private readonly record struct MocapTraversalStep(
      int ParentStep,
      int FinJointIndex);

  private sealed record ParsedMocapClip(
      string Name,
      int FrameCount,
      float[] ScaleValues,
      short[] RotationValues,
      short[] TranslationValues,
      JointMocapData[] JointMocapScales,
      JointMocapData[] JointMocapRotations,
      JointMocapData[] JointMocapTranslations);

  private sealed record CachedMocapClip(
      string Name,
      int FrameCount,
      Vector3[]? HipTranslations,
      Quaternion[]?[] RotationsByJoint);

  private static readonly TstltAnimationCache<CachedMocapClip[]> cache_ = new();

  private sealed class MocapScratch {
    public readonly Matrix4x4[] StepNodeMatrices = new Matrix4x4[61];
    public readonly Vector3[] StepNodeScales = new Vector3[61];
    public readonly Matrix4x4[] GlobalMatrices = new Matrix4x4[30];
    public readonly Matrix4x4[] InvParentMatrices = new Matrix4x4[30];
    public readonly int[] InvParentFrameStamp = new int[30];
  }

  private static readonly (float Sin, float Cos)[] sinCosLut_ = CreateSinCosLut_();
  private static readonly MocapTraversalStep[] traversalSteps_ = CreateTraversalSteps_();
  private static readonly int[] mappedJointIndices_ = CreateMappedJointIndices_();

  private static (float Sin, float Cos)[] CreateSinCosLut_() {
    var lut = new (float Sin, float Cos)[4096];
    for (var i = 0; i < lut.Length; ++i) {
      lut[i] = MathF.SinCos(i / 4096.0f * 2 * MathF.PI);
    }

    return lut;
  }

  private static int[] CreateMappedJointIndices_() {
    var seen = new bool[30];
    var indices = new List<int>(16);
    foreach (var jointId in jointIndexByMocapIndex_) {
      if (jointId != null && (int) jointId <= 29 && !seen[(int) jointId]) {
        seen[(int) jointId] = true;
        indices.Add((int) jointId);
      }
    }

    return [.. indices];
  }

  private static MocapTraversalStep[] CreateTraversalSteps_() {
    var steps = new List<MocapTraversalStep>(61);
    ushort remaining = 61;
    var stepIndex = 0;
    BuildTraversalStepsRecursive_(60, -1, ref remaining, ref stepIndex, steps);
    return [.. steps];
  }

  private static void BuildTraversalStepsRecursive_(
      int mocapJointOffset,
      int parentStepIndex,
      ref ushort remaining,
      ref int stepIndex,
      List<MocapTraversalStep> steps) {
    var currentStep = stepIndex++;
    var jointId = jointIndexByMocapIndex_[currentStep];
    var finJointIndex = jointId != null && (int) jointId <= 29
        ? (int) jointId.Value
        : -1;
    steps.Add(new MocapTraversalStep(parentStepIndex, finJointIndex));

    if (--remaining == 0) {
      return;
    }

    var (nextSiblingSegmentedAddress, firstChildSegmentedAddress)
        = nextSiblingAndFirstChild_[mocapJointOffset];

    if (firstChildSegmentedAddress != 0) {
      BuildTraversalStepsRecursive_(
          GetOffsetFromSegmentedAddress_(firstChildSegmentedAddress),
          currentStep,
          ref remaining,
          ref stepIndex,
          steps);
    }

    if (remaining == 0) {
      return;
    }

    if (nextSiblingSegmentedAddress != 0) {
      BuildTraversalStepsRecursive_(
          GetOffsetFromSegmentedAddress_(nextSiblingSegmentedAddress),
          parentStepIndex,
          ref remaining,
          ref stepIndex,
          steps);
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

    var (fVar3, fVar4) = sinCosLut_[Truncate(xRotationValue)];
    var (fVar5, fVar6) = sinCosLut_[Truncate(yRotationValue)];
    var (fVar7, fVar8) = sinCosLut_[Truncate(zRotationValue)];

    return new Matrix4x4 {
        M11 = fVar6 * fVar8,
        M21 = fVar3 * fVar5 * fVar8 - fVar4 * fVar7,
        M31 = fVar4 * fVar5 * fVar8 + fVar3 * fVar7,
        M41 = xTranslation,
        M12 = fVar6 * fVar7,
        M22 = fVar3 * fVar5 * fVar7 + fVar4 * fVar8,
        M32 = fVar4 * fVar5 * fVar7 - fVar3 * fVar8,
        M42 = yTranslation,
        M13 = -fVar5,
        M23 = fVar3 * fVar6,
        M33 = fVar4 * fVar6,
        M43 = zTranslation,
        M44 = 1f,
    };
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