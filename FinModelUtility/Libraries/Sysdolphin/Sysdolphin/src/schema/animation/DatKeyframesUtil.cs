using schema.binary;

namespace sysdolphin.schema.animation;

public sealed class DatKeyframe {
  public int Frame { get; init; }
  public float IncomingValue { get; set; }
  public float OutgoingValue { get; set; }
  public float? IncomingTangent { get; set; }
  public float? OutgoingTangent { get; set; }
}

public static class DatKeyframesUtil {
  /// <summary>
  ///   Shamelessly stolen from:
  ///   https://github.com/Ploaj/HSDLib/blob/master/HSDRaw/Tools/FOBJ_Player.cs#L132
  /// </summary> 
  public static void ReadKeyframes(
      IBinaryReader br,
      IDatKeyframes datKeyframes,
      LinkedList<DatKeyframe> keyframes) {
    if (datKeyframes.JointTrackType
        is (< JointTrackType.HSD_A_J_ROTX or > JointTrackType.HSD_A_J_ROTZ)
           and (< JointTrackType.HSD_A_J_TRAX
                or > JointTrackType.HSD_A_J_TRAZ)
           and (< JointTrackType.HSD_A_J_SCAX
                or > JointTrackType.HSD_A_J_SCAZ)) {
      return;
    }

    keyframes.Clear();

    var keys = ReadFObjKeys_(br, datKeyframes);
    Span<InterpolationRegisters> buffer
        = stackalloc InterpolationRegisters[keys.Count];
    var interpolations = GetInterpolationsFromFObjKeys_(
        keys,
        buffer,
        out var singleKeyFrame,
        out var singleKeyValue);

    if (interpolations.Length == 0) {
      if (singleKeyFrame is int frame && frame >= 0) {
        keyframes.AddLast(new DatKeyframe {
            Frame = frame,
            IncomingValue = singleKeyValue,
            OutgoingValue = singleKeyValue,
            OutgoingTangent = null,
        });
      }
      return;
    }

    DatKeyframe? currentKeyframe = null;

    var firstInterpolation = interpolations[0];
    DatKeyframe nextKeyframe = new() {
        Frame = firstInterpolation.FromFrame,
        IncomingValue = firstInterpolation.FromValue,
        OutgoingValue = firstInterpolation.FromValue,
        OutgoingTangent = null,
    };
    if (nextKeyframe.Frame >= 0) {
      keyframes.AddLast(nextKeyframe);
    }

    foreach (var interpolation in interpolations) {
      currentKeyframe = nextKeyframe;
      currentKeyframe.OutgoingValue = interpolation.FromValue;
      currentKeyframe.OutgoingTangent = interpolation.FromTangent;

      var isConstant = interpolation.InterpolationType is
          GxInterpolationType.ConstantSection;
      var isLinear = interpolation.InterpolationType is
          GxInterpolationType.LinearSection;

      nextKeyframe = new() {
          Frame = interpolation.ToFrame,
          // Constant segments hold FromValue across [FromFrame, ToFrame) and
          // jump to ToValue at ToFrame (matching HSD_FObjUpdateVal).
          IncomingValue = isConstant
              ? interpolation.FromValue
              : interpolation.ToValue,
          IncomingTangent = interpolation.ToTangent,
          OutgoingValue = interpolation.ToValue,
      };

      if (nextKeyframe.Frame >= 0) {
        keyframes.AddLast(nextKeyframe);
      }

      if (isConstant || isLinear) {
        currentKeyframe.OutgoingTangent = nextKeyframe.IncomingTangent = null;
      }
    }
  }

  private readonly struct InterpolationRegisters {
    public required GxInterpolationType InterpolationType { get; init; }
    public required float FromValue { get; init; }
    public required float ToValue { get; init; }
    public required float FromTangent { get; init; }
    public required float ToTangent { get; init; }
    public required int FromFrame { get; init; }
    public required int ToFrame { get; init; }
  }

  /// <summary>
  ///   Helper method for getting the interpolations between each of the FObj
  ///   keyframes, matching HSD_FObjInterpret in main.dol (0x8036b030):
  ///   key_k's opcode governs the segment [frame_k, frame_{k+1}].
  /// </summary>
  private static ReadOnlySpan<InterpolationRegisters>
      GetInterpolationsFromFObjKeys_(
          IReadOnlyList<FObjKey> keys,
          Span<InterpolationRegisters> buffer,
          out int? singleKeyFrame,
          out float singleKeyValue) {
    var index = 0;

    float p0 = 0;
    float p1 = 0;
    float d0 = 0;
    float d1 = 0;
    var op = GxInterpolationType.None;
    var opPrev = GxInterpolationType.None;
    var hasFirstKey = false;
    var prevFrame = 0;

    foreach (var key in keys) {
      opPrev = op;
      op = key.InterpolationType;

      switch (op) {
        case GxInterpolationType.FromTangentSetter:
          d0 = d1;
          d1 = key.Tangent;
          continue;
        case GxInterpolationType.ConstantSection:
        case GxInterpolationType.LinearSection:
          p0 = p1;
          p1 = key.Value;
          if (opPrev != GxInterpolationType.FromTangentSetter) {
            d0 = d1;
            d1 = 0;
          }
          break;
        case GxInterpolationType.SplineTo0Section:
          p0 = p1;
          p1 = key.Value;
          d0 = d1;
          d1 = 0;
          break;
        case GxInterpolationType.SplineSection:
          p0 = p1;
          p1 = key.Value;
          d0 = d1;
          d1 = key.Tangent;
          break;
        case GxInterpolationType.FromValueSetter:
          p1 = key.Value;
          break;
      }

      if (!hasFirstKey) {
        hasFirstKey = true;
        prevFrame = key.Frame;
        continue;
      }

      if (prevFrame != key.Frame) {
        buffer[index++] = new InterpolationRegisters {
            InterpolationType = opPrev,
            FromValue = p0,
            ToValue = p1,
            FromTangent = d0,
            ToTangent = d1,
            FromFrame = prevFrame,
            ToFrame = key.Frame,
        };
      }

      prevFrame = key.Frame;
    }

    singleKeyFrame = hasFirstKey && index == 0 ? prevFrame : null;
    singleKeyValue = p1;

    return buffer[..index];
  }

  private class FObjKey {
    public required GxInterpolationType InterpolationType { get; init; }
    public required float Value { get; init; }
    public required int Frame { get; init; }
    public required float Tangent { get; init; }
  }

  /// <summary>
  ///   Helper method for reading the FObj keyframes.
  /// 
  ///   Shamelessly stolen from:
  ///   https://github.com/Ploaj/HSDLib/blob/master/HSDRaw/Tools/FOBJ_Decoder.cs#L47
  /// </summary>
  private static IReadOnlyList<FObjKey> ReadFObjKeys_(
      IBinaryReader br,
      IDatKeyframes datKeyframes) {
    br.PushMemberEndianness(Endianness.LittleEndian);

    var valueScale = (uint) (1 << (datKeyframes.ValueFlag & 0x1F));
    var tangentScale = (uint) (1 << (datKeyframes.TangentFlag & 0x1F));

    var valueFormat = (GXAnimDataFormat) (datKeyframes.ValueFlag & 0xE0);
    var tangentFormat = (GXAnimDataFormat) (datKeyframes.TangentFlag & 0xE0);

    var keys = new List<FObjKey>();
    br.ScopedReadAt(
        datKeyframes.DataOffset,
        (int) datKeyframes.DataLength,
        () => {
          // TODO: Will probably need to do something else to handle this
          var clock = 0; //-datKeyframes.StartFrame;

          while (!br.Eof) {
            var type = ReadPacked_(br);
            var interpolation = (GxInterpolationType) (type & 0x0F);
            int numOfKey = (type >> 4) + 1;

            if (interpolation == GxInterpolationType.None) {
              break;
            }

            for (int i = 0; i < numOfKey; i++) {
              var value = 0f;
              var tan = 0f;
              var time = 0;

              switch (interpolation) {
                case GxInterpolationType.ConstantSection:
                case GxInterpolationType.LinearSection:
                case GxInterpolationType.SplineTo0Section:
                  value = ParseFloat_(br, valueFormat, valueScale);
                  time = ReadPacked_(br);
                  break;
                case GxInterpolationType.SplineSection:
                  value = ParseFloat_(br, valueFormat, valueScale);
                  tan = ParseFloat_(br, tangentFormat, tangentScale);
                  time = ReadPacked_(br);
                  break;
                case GxInterpolationType.FromTangentSetter:
                  tan = ParseFloat_(br, tangentFormat, tangentScale);
                  break;
                case GxInterpolationType.FromValueSetter:
                  value = ParseFloat_(br, valueFormat, valueScale);
                  break;
                default:
                  throw new Exception("Unknown Interpolation Type " +
                                      interpolation.ToString("X"));
              }

              keys.Add(new FObjKey {
                  InterpolationType = interpolation,
                  Value = value,
                  Frame = clock,
                  Tangent = tan,
              });

              clock += time;
            }
          }
        });

    br.PopEndianness();

    return keys;
  }

  /// <summary>
  ///   Shamelessly stolen from:
  ///   https://github.com/Ploaj/HSDLib/blob/master/HSDRaw/BinaryReaderExt.cs#L249C9-L259C10
  /// </summary>
  private static int ReadPacked_(IBinaryReader br) {
    int result = 0;
    int shift = 0;
    int parse;

    do {
      parse = br.ReadByte();
      result |= (parse & 0x7F) << shift;
      shift += 7;
    } while ((parse & 0x80) != 0);

    return result;
  }

  private static float ParseFloat_(IBinaryReader br,
                                   GXAnimDataFormat format,
                                   float scale)
    => format switch {
        GXAnimDataFormat.Float  => br.ReadSingle(),
        GXAnimDataFormat.Short  => br.ReadInt16() / scale,
        GXAnimDataFormat.UShort => br.ReadUInt16() / scale,
        GXAnimDataFormat.SByte  => br.ReadSByte() / scale,
        GXAnimDataFormat.Byte   => br.ReadByte() / scale,
        _                       => 0
    };
}