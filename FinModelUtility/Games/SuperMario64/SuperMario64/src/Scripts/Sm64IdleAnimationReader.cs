using System.Buffers.Binary;
using System.Numerics;

using f3dzex2.io;

using sm64.memory;
using sm64.Scripts;

namespace sm64;

public sealed record Sm64IdlePose(
    Vector3 RootTranslation,
    IReadOnlyList<Vector3> BoneRotationsDegrees);

public static class Sm64IdleAnimationReader {
  private const uint DOOR_ANIM_TABLE_SEGMENTED_ADDRESS = 0x030156C0u;

  public static bool TryGetAnimationSource(
      Object3D sm64Object,
      out uint animTableSegmentedAddress,
      out int animIndex) {
    animTableSegmentedAddress = 0;
    animIndex = 0;

    if (sm64Object.Behavior_Name.Contains(
            "Door",
            StringComparison.OrdinalIgnoreCase)) {
      return false;
    }

    var foundAnimIndex = -1;
    foreach (var cmd in sm64Object.ParseBehavior(sm64Object.level?.Memory)) {
      var data = cmd.data;
      if (data.Length < 8) {
        continue;
      }

      // Behavior command 0x27 (load_animations) targeting offset 0x26 (oAnimations = 0x120)
      if (data[0] == 0x27 && data[1] == 0x26) {
        animTableSegmentedAddress = BinaryPrimitives.ReadUInt32BigEndian(
            data.AsSpan(4, 4));
      } else if (data[0] == 0x28 && foundAnimIndex < 0) {
        // Behavior command 0x28 (animate) sets the initial animation index
        foundAnimIndex = data[1];
      }
    }

    if (animTableSegmentedAddress == 0 ||
        animTableSegmentedAddress == DOOR_ANIM_TABLE_SEGMENTED_ADDRESS) {
      return false;
    }

    animIndex = foundAnimIndex >= 0 ? foundAnimIndex : 0;
    return true;
  }

  public static bool TryReadIdlePose(
      IReadOnlySm64Memory memory,
      uint animTableSegmentedAddress,
      int animIndex,
      byte? areaId,
      int minBoneCount,
      out Sm64IdlePose? idlePose) {
    idlePose = null;
    if (animTableSegmentedAddress == 0 || animIndex < 0 || minBoneCount <= 0) {
      return false;
    }

    var tableEntryAddr = animTableSegmentedAddress + (uint) (animIndex * 4);
    if (!Sm64AnimationReader.TryGetSegmentSpan_(memory, tableEntryAddr, areaId, 4, out var tableSpan)) {
      return false;
    }

    var animSegAddr = BinaryPrimitives.ReadUInt32BigEndian(tableSpan);
    if (!Sm64AnimationReader.TryGetSegmentSpan_(memory, animSegAddr, areaId, 24, out var headerSpan)) {
      return false;
    }

    var startFrame = BinaryPrimitives.ReadInt16BigEndian(headerSpan.Slice(4, 2));
    var loopEnd = BinaryPrimitives.ReadInt16BigEndian(headerSpan.Slice(8, 2));
    var frame = startFrame >= 0 && startFrame < loopEnd ? startFrame : 0;

    var valuesSegAddr = BinaryPrimitives.ReadUInt32BigEndian(
        headerSpan.Slice(12, 4));
    var indexSegAddr = BinaryPrimitives.ReadUInt32BigEndian(
        headerSpan.Slice(16, 4));

    if (!Sm64AnimationReader.TryGetSegmentSpan_(memory, indexSegAddr, areaId, 12, out var indexSpan) ||
        !Sm64AnimationReader.TryGetSegmentSpan_(memory, valuesSegAddr, areaId, 2, out var valuesSpan)) {
      return false;
    }

    var boneEntryCount = (indexSpan.Length / 12) - 1;
    if (boneEntryCount < minBoneCount) {
      return false;
    }

    var rootTranslation = new Vector3(
        Sm64AnimationReader.ReadChannelValue(indexSpan, valuesSpan, 0, frame),
        Sm64AnimationReader.ReadChannelValue(indexSpan, valuesSpan, 1, frame),
        Sm64AnimationReader.ReadChannelValue(indexSpan, valuesSpan, 2, frame));

    var boneRotations = new Vector3[boneEntryCount];
    const float shortToDegrees = 360f / 65536f;
    for (var b = 0; b < boneEntryCount; ++b) {
      var channelBase = 3 + b * 3;
      boneRotations[b] = new Vector3(
          Sm64AnimationReader.ReadChannelValue(indexSpan, valuesSpan, channelBase + 0, frame) *
          shortToDegrees,
          Sm64AnimationReader.ReadChannelValue(indexSpan, valuesSpan, channelBase + 1, frame) *
          shortToDegrees,
          Sm64AnimationReader.ReadChannelValue(indexSpan, valuesSpan, channelBase + 2, frame) *
          shortToDegrees);
    }

    idlePose = new Sm64IdlePose(rootTranslation, boneRotations);
    return true;
  }
}
