using System.Buffers.Binary;
using System.Numerics;

using f3dzex2.io;

using fin.animation.keyframes;
using fin.io;
using fin.math.rotations;
using fin.model;
using fin.model.impl;

using sm64.memory;
using sm64.schema;
using sm64.Scripts;

namespace sm64;

public static class Sm64AnimationReader {
  public static bool TryImportFromM64AnimFile(
      IReadOnlyTreeFile animFile,
      IReadOnlyDictionary<int, IBone> animatedBones,
      ModelImpl model) {
    var bytes = animFile.ReadAllBytes();
    return TryImportFromM64AnimBytes(
        bytes,
        animFile.NameWithoutExtension.ToString(),
        animatedBones,
        model);
  }

  public static bool TryImportFromM64AnimBytes(
      ReadOnlySpan<byte> bytes,
      string name,
      IReadOnlyDictionary<int, IBone> animatedBones,
      ModelImpl model) {
    if (bytes.Length < 24 || animatedBones.Count == 0) {
      return false;
    }

    var valuesOffset = BinaryPrimitives.ReadUInt32BigEndian(bytes.Slice(12, 4));
    var indexOffset = BinaryPrimitives.ReadUInt32BigEndian(bytes.Slice(16, 4));
    if (indexOffset >= bytes.Length || valuesOffset >= bytes.Length) {
      return false;
    }

    return TryBuildAnimationFromSpans_(
        bytes[..24],
        bytes[(int) indexOffset..],
        bytes[(int) valuesOffset..],
        name,
        animatedBones,
        model);
  }

  public static int ImportFromSegmentTable(
      IReadOnlySm64Memory memory,
      uint animTableSegmentedAddress,
      byte? areaId,
      IReadOnlyDictionary<int, IBone> animatedBones,
      ModelImpl model) {
    if (animTableSegmentedAddress == 0 || animatedBones.Count == 0) {
      return 0;
    }

    IoUtils.SplitSegmentedAddress(
        animTableSegmentedAddress,
        out var tableSeg,
        out var tableOff);
    var tableSegBytes = memory.TryGetSegmentData(tableSeg, areaId);
    if (tableSegBytes == null || tableOff + 4 > tableSegBytes.Length) {
      return 0;
    }

    var imported = 0;
    var firstAnimOffset = uint.MaxValue;
    for (var i = 0; i < 128; ++i) {
      var entryPos = (int) tableOff + i * 4;
      if (entryPos + 4 > tableSegBytes.Length ||
          entryPos >= firstAnimOffset) {
        break;
      }

      var animSegAddr = BinaryPrimitives.ReadUInt32BigEndian(
          tableSegBytes.AsSpan(entryPos, 4));
      if (animSegAddr == 0 || (animSegAddr >> 24) != tableSeg) {
        break;
      }

      firstAnimOffset = Math.Min(firstAnimOffset, animSegAddr & 0x00FFFFFF);

      if (!TryGetSegmentSpan_(memory, animSegAddr, areaId, 24, out var headerSpan)) {
        break;
      }

      var valuesSegAddr = BinaryPrimitives.ReadUInt32BigEndian(
          headerSpan.Slice(12, 4));
      var indexSegAddr = BinaryPrimitives.ReadUInt32BigEndian(
          headerSpan.Slice(16, 4));
      if (!TryGetSegmentSpan_(memory, indexSegAddr, areaId, 12, out var indexSpan) ||
          !TryGetSegmentSpan_(memory, valuesSegAddr, areaId, 2, out var valuesSpan)) {
        continue;
      }

      if (TryBuildAnimationFromSpans_(
              headerSpan,
              indexSpan,
              valuesSpan,
              $"anim_{i:D2}",
              animatedBones,
              model)) {
        imported++;
      }
    }

    return imported;
  }

  public static short ReadChannelValue(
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
    if (maxFrames == 0) {
      return 0;
    }

    var valueIndex = valueOffset + (frame < maxFrames ? frame : maxFrames - 1);
    if (valueIndex * 2 + 2 > valuesSpan.Length) {
      return 0;
    }

    return BinaryPrimitives.ReadInt16BigEndian(
        valuesSpan.Slice(valueIndex * 2, 2));
  }

  private static bool TryBuildAnimationFromSpans_(
      ReadOnlySpan<byte> headerSpan,
      ReadOnlySpan<byte> indexSpan,
      ReadOnlySpan<byte> valuesSpan,
      string name,
      IReadOnlyDictionary<int, IBone> animatedBones,
      ModelImpl model) {
    var flags = (AnimationFlags) BinaryPrimitives.ReadInt16BigEndian(headerSpan.Slice(0, 2));
    var startFrame = (int) BinaryPrimitives.ReadInt16BigEndian(headerSpan.Slice(4, 2));
    var loopEnd = (int) BinaryPrimitives.ReadInt16BigEndian(headerSpan.Slice(8, 2));
    if (loopEnd <= 0 || loopEnd < startFrame) {
      return false;
    }

    var maxBoneCount = animatedBones.Keys.Max() + 1;
    var indexEntryBones = (indexSpan.Length / 12) - 1;
    if (indexEntryBones <= 0) {
      return false;
    }

    var boneCount = Math.Min(maxBoneCount, indexEntryBones);
    var frameStart = Math.Max(0, startFrame);
    var frameCount = Math.Max(1, loopEnd - frameStart);

    var animation = model.AnimationManager.AddAnimation();
    animation.Name = name;
    animation.FrameRate = 30;
    animation.FrameCount = frameCount;
    animation.UseLoopingInterpolation = !flags.HasFlag(AnimationFlags.NO_LOOP);

    var backward = flags.HasFlag(AnimationFlags.BACKWARD);

    if (animatedBones.TryGetValue(0, out var rootPartBone)) {
      var boneTracks = animation.GetOrCreateBoneTracks(rootPartBone);
      var bindTranslation = rootPartBone.Transform.LocalTranslation;
      var posTrack = boneTracks.UseSeparateTranslationKeyframes(frameCount);
      var rotTrack = boneTracks.UseCombinedQuaternionKeyframes(frameCount);

      for (var i = 0; i < frameCount; ++i) {
        var sampleFrame = loopEnd == frameStart
            ? frameStart
            : (backward ? (loopEnd - 1 - i) : (frameStart + i));
        var tx = bindTranslation.X + ReadChannelValue(indexSpan, valuesSpan, 0, sampleFrame);
        var ty = bindTranslation.Y + ReadChannelValue(indexSpan, valuesSpan, 1, sampleFrame);
        var tz = bindTranslation.Z + ReadChannelValue(indexSpan, valuesSpan, 2, sampleFrame);
        posTrack.SetKeyframe(0, i, tx);
        posTrack.SetKeyframe(1, i, ty);
        posTrack.SetKeyframe(2, i, tz);

        rotTrack.SetKeyframe(
            i,
            ReadBoneQuaternion_(indexSpan, valuesSpan, 0, sampleFrame));
      }
    }

    for (var b = 1; b < boneCount; ++b) {
      if (!animatedBones.TryGetValue(b, out var bone)) {
        continue;
      }

      var boneTracks = animation.GetOrCreateBoneTracks(bone);
      var rotTrack = boneTracks.UseCombinedQuaternionKeyframes(frameCount);
      for (var i = 0; i < frameCount; ++i) {
        var sampleFrame = loopEnd == frameStart
            ? frameStart
            : (backward ? (loopEnd - 1 - i) : (frameStart + i));
        rotTrack.SetKeyframe(
            i,
            ReadBoneQuaternion_(indexSpan, valuesSpan, b, sampleFrame));
      }
    }

    return true;
  }

  private static Quaternion ReadBoneQuaternion_(
      ReadOnlySpan<byte> indexSpan,
      ReadOnlySpan<byte> valuesSpan,
      int boneIdx,
      int sampleFrame) {
    const float shortToDegrees = 360f / 65536f;
    var channelBase = 3 + boneIdx * 3;
    var deg = new Vector3(
        ReadChannelValue(indexSpan, valuesSpan, channelBase + 0, sampleFrame) * shortToDegrees,
        ReadChannelValue(indexSpan, valuesSpan, channelBase + 1, sampleFrame) * shortToDegrees,
        ReadChannelValue(indexSpan, valuesSpan, channelBase + 2, sampleFrame) * shortToDegrees);
    var mat = GeoScriptsV2.CreateXyzRotationMatrix(deg).Impl;
    return Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(mat));
  }

  internal static bool TryGetSegmentSpan_(
      IReadOnlySm64Memory memory,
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
    var data = memory.TryGetSegmentData(segment, areaId);
    if (data == null || offset + minBytes > data.Length) {
      return false;
    }

    span = data.AsSpan((int) offset);
    return true;
  }
}
