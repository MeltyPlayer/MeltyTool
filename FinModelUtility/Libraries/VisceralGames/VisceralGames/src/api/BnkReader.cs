using System.Collections;
using System.Numerics;

using fin.animation.keyframes;
using fin.animation.types.quaternion;
using fin.animation.types.vector3;
using fin.data.queues;
using fin.io;
using fin.model;

using schema.binary;


namespace visceral.api;

public sealed class BnkReader {
  public enum MaybeBoneType {
    ROOT = 0x2,
    SELECTOR = 0x3,
    PARENT = 0x5,
    RATE = 0x8,
    ANIMATED = 0x16,
  }

  public enum AxisType : byte {
    ROT_X,
    ROT_Y,
    ROT_Z,
    ROT_W,
    POS_X,
    POS_Y,
    POS_Z,
    SCALE_X,
    SCALE_Y,
    SCALE_Z,
  }

  public enum KeyframeType : byte {
    ONLY_KEYFRAME = 0x0,
    CUBIC_SPLINE_COEFFICIENTS_3_TO_4 = 0x1,
    CUBIC_SPLINE_COEFFICIENTS_2_TO_4 = 0x2,
    CUBIC_SPLINE_COEFFICIENTS_1_TO_4 = 0x3,
    FLOATS = 0x4,
    BYTE_GRADIENT = 0x6,
    SHORT_GRADIENT = 0x7,
    SINGLETON_0 = 0xC,
    SINGLETON_1 = 0xD,
    BITSET = 0xE,
  }

  public void ReadBnk(IModel model,
                      IReadOnlyStandaloneFile bnkFile,
                      IReadOnlyStandaloneFile? rcbFile,
                      IBone[] bones) {
    using var bnkBr =
        new SchemaBinaryReader(bnkFile.OpenRead(), Endianness.LittleEndian);

    bnkBr.Position = 0x24;
    var headerCount = bnkBr.ReadUInt32();
    var headerOffsetOffset = bnkBr.ReadUInt32();

    bnkBr.Position = headerOffsetOffset;
    var headerOffsets = bnkBr.ReadUInt32s(headerCount);

    foreach (var headerOffset in headerOffsets) {
      bnkBr.Position = headerOffset;

      var animationNameOffset = bnkBr.ReadUInt32();
      var animationName =
          bnkBr.ScopedReadAt(animationNameOffset, () => bnkBr.ReadNullTerminatedString());
      var rootOffset = bnkBr.ReadUInt32();

      var animationDataOffsets = CollectAnimationDataOffsets_(bnkBr, rootOffset);
      for (var i = 0; i < animationDataOffsets.Count; ++i) {
        var finAnimation = model.AnimationManager.AddAnimation();
        finAnimation.Name = i == 0 ? animationName : $"{animationName}_{i}";
        finAnimation.FrameRate = 30;
        finAnimation.UseLoopingInterpolation = false;

        bnkBr.Position = animationDataOffsets[i];
        if (GeoModelImporter.STRICT_DAT) {
          this.ReadAnimationData_(bnkBr, rcbFile, bones, finAnimation);
        } else {
          try {
            this.ReadAnimationData_(bnkBr, rcbFile, bones, finAnimation);
          } catch (Exception) {
            finAnimation.Name = $"* {finAnimation.Name}";
          }
        }
      }
    }
  }

  private static IReadOnlyList<uint> CollectAnimationDataOffsets_(
      IBinaryReader bnkBr,
      uint rootOffset) {
    var animationDataOffsets = new List<uint>();
    var visited = new HashSet<uint>();
    var maybeBoneOffsetQueue = new FinQueue<uint>(rootOffset);
    while (maybeBoneOffsetQueue.TryDequeue(out var maybeBoneOffset)) {
      if (!visited.Add(maybeBoneOffset)) {
        continue;
      }

      bnkBr.Position = maybeBoneOffset;

      var boneType = (MaybeBoneType) bnkBr.ReadByte();
      var childCount = bnkBr.ReadByte();
      var maybeId = bnkBr.ReadByte();
      var unk1 = bnkBr.ReadByte();

      var someMetadataOffset = bnkBr.ReadUInt32();
      var unk2 = bnkBr.ReadUInt32();

      if (childCount > 0) {
        maybeBoneOffsetQueue.Enqueue(bnkBr.ReadUInt32s(childCount));
      }

      if (boneType == MaybeBoneType.ANIMATED) {
        animationDataOffsets.Add(bnkBr.ReadUInt32());
      }
    }

    return animationDataOffsets;
  }

  private void ReadAnimationData_(IBinaryReader bnkBr,
                                  IReadOnlyStandaloneFile? rcbFile,
                                  IBone[] bones,
                                  IModelAnimation finAnimation) {
    var animDataStart = bnkBr.Position;
    var unkHash = bnkBr.ReadUInt32();
    var maybeVersion = bnkBr.ReadUInt32();

    uint standaloneCommandPrefix;
    ushort extraAxisCount;
    uint someHashFromRcb;
    bool isLooping;
    uint animationType;
    bool hasScale = false;
    bool usesHalfAngleExpMap = false;

    if (maybeVersion == 0xC) {
      standaloneCommandPrefix = bnkBr.ReadUInt32();
      bnkBr.Position += 4;
      extraAxisCount = (ushort) bnkBr.ReadUInt32();
      bnkBr.Position += 4;
      someHashFromRcb = bnkBr.ReadUInt32();
      isLooping = bnkBr.ReadUInt32() != 0;
      bnkBr.Position += 12; // f20 (float) + u24 (axis flags) + u28

      var flagsAndType = bnkBr.ReadUInt32();
      animationType = flagsAndType & 0xFFFF;
      hasScale = (flagsAndType & 0x80000000) == 0;
      usesHalfAngleExpMap = animationType == 4;

      // Skip remaining v0xC header fields (event count/offset + alignment padding) to +0x40.
      bnkBr.Position = animDataStart + 0x40;
    } else {
      isLooping = bnkBr.ReadUInt32() != 0;
      var unk4 = bnkBr.ReadUInt16();
      extraAxisCount = bnkBr.ReadUInt16();
      var unk6 = bnkBr.ReadUInt32();

      someHashFromRcb = bnkBr.ReadUInt32();
      standaloneCommandPrefix = bnkBr.ReadUInt32();

      bnkBr.Position += 4;

      animationType = bnkBr.ReadUInt16();
      var unk7 = bnkBr.ReadUInt16();

      // These are unknown
      bnkBr.Position += 4 * 3;
    }

    using var rcbEr =
        new SchemaBinaryReader(rcbFile.OpenRead(),
                               Endianness.LittleEndian);
    rcbEr.Position = 0x20;
    var definitionsCount = rcbEr.ReadUInt32();
    var definitionsOffset = rcbEr.ReadUInt32();
    rcbEr.Position = definitionsOffset;

    uint? bitMaskOffsetOffset = null;
    for (var d = 0; d < definitionsCount; ++d) {
      var hash = rcbEr.ReadUInt32();
      var ptr = rcbEr.ReadUInt32();
      if (hash == someHashFromRcb) {
        bitMaskOffsetOffset = ptr;
        break;
      }
    }

    if (bitMaskOffsetOffset == null) {
      throw new InvalidDataException(
          $"Could not find RCB bitmask definition 0x{someHashFromRcb:X8}.");
    }

    rcbEr.Position = bitMaskOffsetOffset.Value;
    var bitMaskOffset = rcbEr.ReadUInt32();
    var bitMaskLength = rcbEr.ReadUInt32();

    rcbEr.Position = bitMaskOffset;
    var bitMaskArray =
        new BitArray(
            rcbEr.ReadBytes(
                (int) Math.Ceiling(bitMaskLength / 8f)));

    if (animationType is 1 or 3 or 4) {
      ReadAnimationType1_(finAnimation,
                          bnkBr,
                          bones,
                          bitMaskArray,
                          bitMaskLength,
                          standaloneCommandPrefix,
                          extraAxisCount,
                          isV12: maybeVersion == 0xC,
                          hasBlockByteSize: animationType is 3 or 4,
                          hasScale: hasScale,
                          usesHalfAngleExpMap: usesHalfAngleExpMap);
    } else if (animationType == 0) {
      ReadAnimationType0_(finAnimation,
                          bnkBr,
                          bones,
                          bitMaskArray,
                          bitMaskLength);
    } else {
      throw new NotImplementedException(
          $"Unsupported BNK animation type {animationType}.");
    }
  }

  private void ReadAnimationType0_(
      IModelAnimation finAnimation,
      IBinaryReader bnkBr,
      IBone[] bones,
      BitArray bitMaskArray,
      uint bitMaskLength) {
    bnkBr.Position += 0x18;

    var boneCount = bnkBr.ReadUInt16();
    var boneSectionLength = bnkBr.ReadUInt16();

    bnkBr.Position += 8;

    var animLen = bnkBr.ReadUInt16();
    var animLenTimes2 = bnkBr.ReadUInt16();
    var frameRate = bnkBr.ReadUInt16();
    var type2BoneCount = bnkBr.ReadUInt16();
    var type1BoneCount = bnkBr.ReadUInt16();
    var unk5e = bnkBr.ReadUInt16();
    var unk60 = bnkBr.ReadUInt16();
    var type8BoneCount = bnkBr.ReadUInt16();
    var type16BoneCount = bnkBr.ReadUInt16();
    var stride16 = bnkBr.ReadUInt16();
    var stride8 = bnkBr.ReadUInt16();
    var unk6a = bnkBr.ReadUInt16();

    bnkBr.Position += 12;

    var sectionPtrs = bnkBr.ReadUInt32s(14);
    var sec0Base = (uint) bnkBr.Position;
    var basePtr = sectionPtrs[0];

    uint? GetSectionOffset(int index)
      => sectionPtrs[index] == 0
             ? null
             : sec0Base + (sectionPtrs[index] - basePtr);

    var activeBones = new List<IBone>(boneCount);
    for (var b = 0; b < bitMaskLength; ++b) {
      if (bitMaskArray[b] && b < bones.Length) {
        activeBones.Add(bones[b]);
      }
    }

    var trackedBoneCount = Math.Min((int) boneCount, activeBones.Count);
    var boneTypes = bnkBr.ReadBytes(boneCount);

    var staticTransBones = new List<int>();
    var type8Bones = new List<int>();
    var type16Bones = new List<int>();
    var type1Bones = new List<int>();
    var type2Bones = new List<int>();
    for (var i = 0; i < trackedBoneCount; ++i) {
      var bt = boneTypes[i];
      if ((bt & 0x08) != 0) {
        type8Bones.Add(i);
      } else if ((bt & 0x10) != 0) {
        type16Bones.Add(i);
      } else {
        staticTransBones.Add(i);
      }

      if ((bt & 0x01) != 0) {
        type1Bones.Add(i);
      } else if ((bt & 0x02) != 0) {
        type2Bones.Add(i);
      }
    }

    var boneTracks = new IBoneTracks[trackedBoneCount];
    var transTracks = new ISeparateVector3Keyframes<Keyframe<float>>[trackedBoneCount];
    var rotTracks = new ISeparateEulerRadiansKeyframes<Keyframe<float>>[trackedBoneCount];
    for (var i = 0; i < trackedBoneCount; ++i) {
      boneTracks[i] = finAnimation.GetOrCreateBoneTracks(activeBones[i]);
      transTracks[i] = boneTracks[i].UseSeparateTranslationKeyframes();
      rotTracks[i] = boneTracks[i].UseSeparateEulerRadiansKeyframes();
    }

    // Read static & base translations (sections 4, 7, 8)
    const float inv1024 = 1f / 1024f;
    var baseTrans = new float[trackedBoneCount, 3];

    void ReadVec3Section(int sectionIndex, IReadOnlyList<int> targetBones) {
      var offset = GetSectionOffset(sectionIndex);
      if (offset == null || targetBones.Count == 0) {
        return;
      }

      bnkBr.Position = offset.Value;
      foreach (var bi in targetBones) {
        baseTrans[bi, 0] = bnkBr.ReadSingle();
        baseTrans[bi, 1] = bnkBr.ReadSingle();
        baseTrans[bi, 2] = bnkBr.ReadSingle();
      }
    }

    ReadVec3Section(4, staticTransBones);
    ReadVec3Section(7, type8Bones);
    ReadVec3Section(8, type16Bones);

    // Static rotations (sec[2]) and animated rotation baselines (sec[1])
    const float shortAngleScale = MathF.PI / 32768f;
    const float deltaAngleScale = MathF.PI / 2048f;
    var baseRot = new float[trackedBoneCount, 3];

    void ReadRotSection(int sectionIndex, IReadOnlyList<int> targetBones) {
      var offset = GetSectionOffset(sectionIndex);
      if (offset == null || targetBones.Count == 0) {
        return;
      }

      bnkBr.Position = offset.Value;
      foreach (var bi in targetBones) {
        baseRot[bi, 0] = bnkBr.ReadInt16() * shortAngleScale;
        baseRot[bi, 1] = bnkBr.ReadInt16() * shortAngleScale;
        baseRot[bi, 2] = bnkBr.ReadInt16() * shortAngleScale;
      }
    }

    ReadRotSection(2, type1Bones);
    ReadRotSection(1, type2Bones);

    // Axis masks: sec[10] (type8), sec[11] (type16), sec[9] (type2)
    var type8Axes = GetTwoBitAxes_(bnkBr, GetSectionOffset(10), type8Bones.Count);
    var type16Axes = GetTwoBitAxes_(bnkBr, GetSectionOffset(11), type16Bones.Count);
    var type2Axes = GetComponentBitAxes_(bnkBr, GetSectionOffset(9), type2Bones.Count);

    // Emit constant tracks at frame 0 for static translation/rotation bones
    foreach (var bi in staticTransBones) {
      for (var a = 0; a < 3; ++a) {
        transTracks[bi].Axes[a].SetKeyframe(0, baseTrans[bi, a]);
      }
    }
    foreach (var bi in type1Bones) {
      for (var a = 0; a < 3; ++a) {
        rotTracks[bi].Axes[a].SetKeyframe(0, baseRot[bi, a]);
      }
    }

    // Non-animated axes on type8/type16/type2 bones also stay at baseline
    void EmitConstantAxesForAnimatedTrans(
        IReadOnlyList<int> targetBones,
        IReadOnlyList<int[]> axesList) {
      for (var i = 0; i < targetBones.Count; ++i) {
        var bi = targetBones[i];
        var active = axesList[i];
        for (var a = 0; a < 3; ++a) {
          if (!active.Contains(a)) {
            transTracks[bi].Axes[a].SetKeyframe(0, baseTrans[bi, a]);
          }
        }
      }
    }

    EmitConstantAxesForAnimatedTrans(type8Bones, type8Axes);
    EmitConstantAxesForAnimatedTrans(type16Bones, type16Axes);

    for (var i = 0; i < type2Bones.Count; ++i) {
      var bi = type2Bones[i];
      var active = type2Axes[i];
      for (var a = 0; a < 3; ++a) {
        if (!active.Contains(a)) {
          rotTracks[bi].Axes[a].SetKeyframe(0, baseRot[bi, a]);
        }
      }
    }

    var totalFrames = Math.Max((int) animLen, 1);
    if (frameRate > 0) {
      finAnimation.FrameRate = frameRate;
    }

    // Per-frame 16-bit quantized translations (sec[5])
    var sec5Offset = GetSectionOffset(5);
    if (sec5Offset != null && stride16 > 0 && type8Bones.Count > 0) {
      for (var f = 0; f < animLen; ++f) {
        bnkBr.Position = sec5Offset.Value + f * stride16 * 2L;
        var row = bnkBr.ReadUInt16s(stride16);
        var col = 0;
        for (var i = 0; i < type8Bones.Count; ++i) {
          var bi = type8Bones[i];
          foreach (var axis in type8Axes[i]) {
            if (col < row.Length) {
              transTracks[bi].Axes[axis].SetKeyframe(
                  f,
                  baseTrans[bi, axis] + row[col++] * inv1024);
            }
          }
        }
      }
    }

    // Per-frame 8-bit quantized translations (sec[6])
    var sec6Offset = GetSectionOffset(6);
    if (sec6Offset != null && stride8 > 0 && type16Bones.Count > 0) {
      for (var f = 0; f < animLen; ++f) {
        bnkBr.Position = sec6Offset.Value + f * (long) stride8;
        var row = bnkBr.ReadBytes(stride8);
        var col = 0;
        for (var i = 0; i < type16Bones.Count; ++i) {
          var bi = type16Bones[i];
          foreach (var axis in type16Axes[i]) {
            if (col < row.Length) {
              transTracks[bi].Axes[axis].SetKeyframe(
                  f,
                  baseTrans[bi, axis] + row[col++] * inv1024);
            }
          }
        }
      }
    }

    // Per-frame variable-bit rotation deltas (sec[12] + sec[13])
    var sec12Offset = GetSectionOffset(12);
    var sec13Offset = GetSectionOffset(13);
    if (sec12Offset != null && sec13Offset != null && type2Bones.Count > 0 && animLen > 0) {
      bnkBr.Position = sec13Offset.Value;
      var frameOffsets = bnkBr.ReadUInt16s(animLen);

      var totalType2Axes = type2Axes.Sum(a => a.Length);
      var maxLastFrameBytes = Math.Max(4, (totalType2Axes * 14 + 7) / 8);

      for (var f = 0; f < animLen; ++f) {
        var relStart = frameOffsets[f];
        var relEnd = f + 1 < animLen ? frameOffsets[f + 1] : relStart + maxLastFrameBytes;
        var byteLen = Math.Max(relEnd - relStart, 1);

        bnkBr.Position = sec12Offset.Value + relStart;
        var available = (int) Math.Min(byteLen, bnkBr.Length - bnkBr.Position);
        var chunk = bnkBr.ReadBytes(available);
        var bitReader = new BitReaderMsb_(chunk);

        for (var i = 0; i < type2Bones.Count; ++i) {
          var bi = type2Bones[i];
          foreach (var axis in type2Axes[i]) {
            var delta = ReadType0RotationDelta_(ref bitReader);
            rotTracks[bi].Axes[axis].SetKeyframe(
                f,
                baseRot[bi, axis] + delta * deltaAngleScale);
          }
        }
      }
    }

    finAnimation.FrameCount = totalFrames;
  }

  private static int[][] GetTwoBitAxes_(
      IBinaryReader br,
      uint? maskOffset,
      int count) {
    var result = new int[count][];
    if (maskOffset == null || count == 0) {
      for (var i = 0; i < count; ++i) {
        result[i] = [0, 1, 2];
      }
      return result;
    }

    br.Position = maskOffset.Value;
    var mask = br.ReadUInt64();
    for (var i = 0; i < count; ++i) {
      var code = (int) ((mask >> (2 * i)) & 0x3);
      result[i] = code switch {
          0 => [0, 1, 2],
          1 => [2],
          2 => [1],
          3 => [0],
          _ => [0, 1, 2],
      };
    }
    return result;
  }

  private static int[][] GetComponentBitAxes_(
      IBinaryReader br,
      uint? maskOffset,
      int count) {
    var result = new int[count][];
    if (maskOffset == null || count == 0) {
      for (var i = 0; i < count; ++i) {
        result[i] = [];
      }
      return result;
    }

    br.Position = maskOffset.Value;
    var mask = br.ReadUInt64();
    for (var i = 0; i < count; ++i) {
      var bits = (int) ((mask >> (3 * i)) & 0x7);
      var axes = new List<int>(3);
      if ((bits & 1) != 0) axes.Add(0);
      if ((bits & 2) != 0) axes.Add(1);
      if ((bits & 4) != 0) axes.Add(2);
      result[i] = axes.ToArray();
    }
    return result;
  }

  private static int ReadType0RotationDelta_(ref BitReaderMsb_ bitReader) {
    var tag = bitReader.ReadBits(2);
    return tag switch {
        0b11 => 0,
        0b01 => (int) bitReader.ReadBits(8),
        0b00 => bitReader.ReadSignedBits(12),
        _    => throw new NotImplementedException($"Unsupported type-0 rotation tag {tag}."),
    };
  }

  private ref struct BitReaderMsb_(ReadOnlySpan<byte> buffer) {
    private readonly ReadOnlySpan<byte> buffer_ = buffer;
    private int bitPos_ = 0;

    public uint ReadBits(int count) {
      uint value = 0;
      for (var i = 0; i < count; ++i) {
        var byteIndex = this.bitPos_ >> 3;
        var bitIndex = 7 - (this.bitPos_ & 7);
        var bit = byteIndex < this.buffer_.Length
                      ? (uint) ((this.buffer_[byteIndex] >> bitIndex) & 1)
                      : 0u;
        value = (value << 1) | bit;
        ++this.bitPos_;
      }
      return value;
    }

    public int ReadSignedBits(int count) {
      var raw = (int) this.ReadBits(count);
      var signBit = 1 << (count - 1);
      if ((raw & signBit) != 0) {
        raw -= 1 << count;
      }
      return raw;
    }
  }

  private void ReadAnimationType1_(
      IModelAnimation finAnimation,
      IBinaryReader bnkBr,
      IBone[] bones,
      BitArray bitMaskArray,
      uint bitMaskLength,
      uint standaloneCommandPrefix,
      ushort extraAxisCount,
      bool isV12,
      bool hasBlockByteSize,
      bool hasScale,
      bool usesHalfAngleExpMap) {
    var expectedFrames = isV12 ? Math.Max((int) standaloneCommandPrefix, 1) : 1;
    var totalFrames = expectedFrames;

    List<(int frame, float value)> ReadAxisKeyframes() {
      var keys = new List<(int frame, float value)>();

      var command = bnkBr.ReadUInt16();
      var upper = command >> 4;
      var lower = command & 0xF;

      if (upper == standaloneCommandPrefix) {
        var keyframeType = (KeyframeType) lower;
        bnkBr.Position -= 1;

        var frame = 0;
        foreach (var keyframeValue in
                 this.ReadKeyframeValuesOfType_(
                     bnkBr,
                     keyframeType,
                     (int) standaloneCommandPrefix)) {
          keys.Add((frame++, keyframeValue));
          totalFrames = Math.Max(totalFrames, frame);
        }

        return keys;
      }

      if (lower != 5) {
        throw new NotImplementedException(
            $"Unsupported BNK axis command 0x{command:X4} (expected prefix 0x{standaloneCommandPrefix:X}).");
      }

      var keyframeCount = upper;
      if (hasBlockByteSize) {
        bnkBr.Position += 2;
      }

      var blockFrame = 0;
      for (var k = 0; k < keyframeCount; ++k) {
        var lengthAndKeyframeType = bnkBr.ReadUInt16();

        var keyframeLength = lengthAndKeyframeType >> 4;
        var keyframeType =
            (KeyframeType) (lengthAndKeyframeType & 0xF);

        bnkBr.Position -= 1;

        var startingKeyframe = blockFrame;
        foreach (var keyframeValue in
                 this.ReadKeyframeValuesOfType_(
                     bnkBr,
                     keyframeType,
                     keyframeLength)) {
          keys.Add((blockFrame++, keyframeValue));
        }

        // v12 chunks share their boundary endpoint frame with the next chunk.
        blockFrame = startingKeyframe +
                     (isV12 ? Math.Max(keyframeLength - 1, 1) : keyframeLength);
        totalFrames = Math.Max(totalFrames, blockFrame);
      }

      return keys;
    }

    static Quaternion ExpMapToQuaternion(float vx, float vy, float vz) {
      var halfAngleSq = vx * vx + vy * vy + vz * vz;
      if (halfAngleSq == 0f) {
        return Quaternion.Identity;
      }

      var halfAngle = MathF.Sqrt(halfAngleSq);
      var scale = halfAngle > 1e-4f
                      ? MathF.Sin(halfAngle) / halfAngle
                      : 1f - halfAngleSq / 6f;
      return Quaternion.Normalize(
          new Quaternion(vx * scale,
                         vy * scale,
                         vz * scale,
                         MathF.Cos(halfAngle)));
    }

    static float[] EvaluateAxisDense(
        List<(int frame, float value)> keys,
        int frameCount) {
      var result = new float[frameCount];
      if (keys.Count == 0) {
        return result;
      }

      var cursor = 0;
      for (var f = 0; f < frameCount; ++f) {
        while (cursor + 1 < keys.Count && keys[cursor + 1].frame <= f) {
          ++cursor;
        }

        var (f0, v0) = keys[cursor];
        if (cursor + 1 >= keys.Count || f <= f0) {
          result[f] = v0;
        } else {
          var (f1, v1) = keys[cursor + 1];
          var span = f1 - f0;
          result[f] = span > 0 ? v0 + (v1 - v0) * ((f - f0) / (float) span) : v1;
        }
      }

      return result;
    }

    for (var b = 0; b < bitMaskLength; ++b) {
      var isActive = bitMaskArray[b];
      if (!isActive) {
        continue;
      }

      var boneTracks = finAnimation.GetOrCreateBoneTracks(bones[b]);
      var translations = boneTracks.UseSeparateTranslationKeyframes();
      var scales = boneTracks.UseSeparateScaleKeyframes();

      ISeparateQuaternionKeyframes<Keyframe<float>>? separateRotations = null;
      ICombinedQuaternionKeyframes<Keyframe<Quaternion>>? combinedRotations =
          null;
      if (usesHalfAngleExpMap) {
        combinedRotations = boneTracks.UseCombinedQuaternionKeyframes();
      } else {
        separateRotations = boneTracks.UseSeparateQuaternionKeyframes();
      }

      List<(int frame, float value)> expRotX = [];
      List<(int frame, float value)> expRotY = [];
      List<(int frame, float value)> expRotZ = [];

      void DecodeAxis(AxisType axisType) {
        var keys = ReadAxisKeyframes();

        switch (axisType) {
          case AxisType.ROT_X:
          case AxisType.ROT_Y:
          case AxisType.ROT_Z:
          case AxisType.ROT_W: {
            if (usesHalfAngleExpMap) {
              if (axisType == AxisType.ROT_X) {
                expRotX = keys;
              } else if (axisType == AxisType.ROT_Y) {
                expRotY = keys;
              } else if (axisType == AxisType.ROT_Z) {
                expRotZ = keys;
              }
            } else {
              var axis = separateRotations!.Axes[axisType - AxisType.ROT_X];
              foreach (var (f, v) in keys) {
                axis.SetKeyframe(f, v);
              }
            }

            break;
          }
          case AxisType.POS_X:
          case AxisType.POS_Y:
          case AxisType.POS_Z: {
            var axis = translations.Axes[axisType - AxisType.POS_X];
            foreach (var (f, v) in keys) {
              axis.SetKeyframe(f, v);
            }

            break;
          }
          case AxisType.SCALE_X:
          case AxisType.SCALE_Y:
          case AxisType.SCALE_Z: {
            var axis = scales.Axes[axisType - AxisType.SCALE_X];
            foreach (var (f, v) in keys) {
              axis.SetKeyframe(f, v);
            }

            break;
          }
        }
      }

      if (!isV12 && b > 0) {
        for (var a = 7; a < 7 + extraAxisCount; ++a) {
          DecodeAxis((AxisType) a);
        }
      }

      var axisCount = isV12 && hasScale ? 10 : 7;
      for (var a = 0; a < axisCount; ++a) {
        DecodeAxis((AxisType) a);
      }

      if (usesHalfAngleExpMap && combinedRotations != null) {
        if (expRotX.Count <= 1 && expRotY.Count <= 1 && expRotZ.Count <= 1) {
          combinedRotations.SetKeyframe(
              0,
              ExpMapToQuaternion(expRotX.Count > 0 ? expRotX[0].value : 0f,
                                 expRotY.Count > 0 ? expRotY[0].value : 0f,
                                 expRotZ.Count > 0 ? expRotZ[0].value : 0f));
        } else {
          var maxFrame = 1;
          if (expRotX.Count > 0) maxFrame = Math.Max(maxFrame, expRotX[^1].frame + 1);
          if (expRotY.Count > 0) maxFrame = Math.Max(maxFrame, expRotY[^1].frame + 1);
          if (expRotZ.Count > 0) maxFrame = Math.Max(maxFrame, expRotZ[^1].frame + 1);

          var vx = EvaluateAxisDense(expRotX, maxFrame);
          var vy = EvaluateAxisDense(expRotY, maxFrame);
          var vz = EvaluateAxisDense(expRotZ, maxFrame);
          for (var f = 0; f < maxFrame; ++f) {
            combinedRotations.SetKeyframe(
                f,
                ExpMapToQuaternion(vx[f], vy[f], vz[f]));
          }
        }
      }
    }

    finAnimation.FrameCount = totalFrames;
  }

  private float[] values_ = new float[4];

  private IEnumerable<float> ReadKeyframeValuesOfType_(
      IBinaryReader br,
      KeyframeType keyframeType,
      int keyframeLength) {
    switch (keyframeType) {
      case KeyframeType.SINGLETON_0: {
        br.Position += 1;
        yield return 0;
        break;
      }
      case KeyframeType.SINGLETON_1: {
        br.Position += 1;
        yield return 1;
        break;
      }
      case KeyframeType.BITSET: {
        br.Position += 1;
        var byteCount = (keyframeLength + 7) / 8;
        var bytes = br.ReadBytes(byteCount);
        for (var i = 0; i < keyframeLength; ++i) {
          yield return ((bytes[i >> 3] >> (i & 7)) & 1) != 0 ? 1f : 0f;
        }
        break;
      }
      case KeyframeType.ONLY_KEYFRAME:
      case KeyframeType.CUBIC_SPLINE_COEFFICIENTS_3_TO_4:
      case KeyframeType.CUBIC_SPLINE_COEFFICIENTS_2_TO_4:
      case KeyframeType.CUBIC_SPLINE_COEFFICIENTS_1_TO_4: {
        var totalValueCount = 1 + (int) keyframeType;
        this.values_.AsSpan().Fill(0);
        for (var i = 0; i < totalValueCount; ++i) {
          if (i > 0) {
            br.Position -= 1;
          }

          this.values_[4 - totalValueCount + i] = br.ReadSingle();
        }

        if (keyframeType == KeyframeType.ONLY_KEYFRAME) {
          yield return this.values_[3];
        } else {
          // TODO: Support this as a keyframe type, rather than
          // precalculating them here.
          for (var f = 0; f < keyframeLength; ++f) {
            yield return ((this.values_[0] * f + this.values_[1]) * f +
                          this.values_[2]) * f + this.values_[3];
          }
        }

        break;
      }
      case KeyframeType.FLOATS: {
        br.Position += 1;

        for (var i = 0; i < keyframeLength; ++i) {
          yield return br.ReadSingle();
        }

        break;
      }
      case KeyframeType.BYTE_GRADIENT:
      case KeyframeType.SHORT_GRADIENT: {
        var bias = br.ReadSingle();
        br.Position -= 1;

        // The scale starts with the final byte from the bias. This was
        // absolutely the hardest thing to figure out with this format,
        // I struggled with this forever lol.
        var scale = br.ReadSingle();

        var values =
            (keyframeType == KeyframeType.BYTE_GRADIENT
                ? br.ReadBytes(keyframeLength)
                    .Select(u => (ushort) u)
                : br.ReadUInt16s(keyframeLength)
                    .Select(u => u))
            .Select(u => u * scale + bias);

        foreach (var keyframe in values) {
          yield return keyframe;
        }

        break;
      }
      default: throw new NotImplementedException();
    }
  }
}