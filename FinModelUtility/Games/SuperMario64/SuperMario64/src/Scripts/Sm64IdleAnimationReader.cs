using System.Buffers.Binary;
using System.Numerics;

using f3dzex2.io;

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
    foreach (var cmd in sm64Object.ParseBehavior()) {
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
    if (!TryGetSegmentSpan_(tableEntryAddr, areaId, 4, out var tableSpan)) {
      return false;
    }

    var animSegAddr = BinaryPrimitives.ReadUInt32BigEndian(tableSpan);
    if (!TryGetSegmentSpan_(animSegAddr, areaId, 24, out var headerSpan)) {
      return false;
    }

    var startFrame = BinaryPrimitives.ReadInt16BigEndian(headerSpan.Slice(4, 2));
    var loopEnd = BinaryPrimitives.ReadInt16BigEndian(headerSpan.Slice(8, 2));
    var frame = startFrame >= 0 && startFrame < loopEnd ? startFrame : 0;

    var valuesSegAddr = BinaryPrimitives.ReadUInt32BigEndian(
        headerSpan.Slice(12, 4));
    var indexSegAddr = BinaryPrimitives.ReadUInt32BigEndian(
        headerSpan.Slice(16, 4));

    if (!TryGetSegmentSpan_(indexSegAddr, areaId, 12, out var indexSpan) ||
        !TryGetSegmentSpan_(valuesSegAddr, areaId, 2, out var valuesSpan)) {
      return false;
    }

    var boneEntryCount = (indexSpan.Length / 12) - 1;
    if (boneEntryCount < minBoneCount) {
      return false;
    }

    var rootTranslation = new Vector3(
        ReadChannelValue_(indexSpan, valuesSpan, 0, frame),
        ReadChannelValue_(indexSpan, valuesSpan, 1, frame),
        ReadChannelValue_(indexSpan, valuesSpan, 2, frame));

    var boneRotations = new Vector3[boneEntryCount];
    const float shortToDegrees = 360f / 65536f;
    for (var b = 0; b < boneEntryCount; ++b) {
      var channelBase = 3 + b * 3;
      boneRotations[b] = new Vector3(
          ReadChannelValue_(indexSpan, valuesSpan, channelBase + 0, frame) *
          shortToDegrees,
          ReadChannelValue_(indexSpan, valuesSpan, channelBase + 1, frame) *
          shortToDegrees,
          ReadChannelValue_(indexSpan, valuesSpan, channelBase + 2, frame) *
          shortToDegrees);
    }

    idlePose = new Sm64IdlePose(rootTranslation, boneRotations);
    return true;
  }

  private static bool TryGetSegmentSpan_(
      uint segmentedAddress,
      byte? areaId,
      int minBytes,
      out ReadOnlySpan<byte> span) {
    span = default;
    if (segmentedAddress == 0) {
      return false;
    }

    IoUtils.SplitSegmentedAddress(
        segmentedAddress,
        out var segment,
        out var offset);
    var data = ROM.Instance.getSegment(segment, areaId);
    if (data == null || offset + minBytes > data.Length) {
      return false;
    }

    span = data.AsSpan((int) offset);
    return true;
  }

  private static short ReadChannelValue_(
      ReadOnlySpan<byte> indexSpan,
      ReadOnlySpan<byte> valuesSpan,
      int channel,
      int frame) {
    var baseOffset = channel * 4;
    if (baseOffset + 4 > indexSpan.Length) {
      return 0;
    }

    var maxFrames = BinaryPrimitives.ReadUInt16BigEndian(
        indexSpan.Slice(baseOffset, 2));
    var valueOffset = BinaryPrimitives.ReadUInt16BigEndian(
        indexSpan.Slice(baseOffset + 2, 2));

    var valueIndex = valueOffset + (frame < maxFrames ? frame : 0);
    if (valueIndex * 2 + 2 > valuesSpan.Length) {
      return 0;
    }

    return BinaryPrimitives.ReadInt16BigEndian(
        valuesSpan.Slice(valueIndex * 2, 2));
  }
}
