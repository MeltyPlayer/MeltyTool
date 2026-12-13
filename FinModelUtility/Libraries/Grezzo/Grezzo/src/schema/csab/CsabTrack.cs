using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.csab;

public enum TrackType {
  POSITION,
  SCALE,
  ROTATION
}

[BinarySchema]
[AlignEnd(4)]
public sealed partial class CsabTrack : IBinaryConvertible {
  [InjectFromContext]
  private Csab? parent_ { get; set; }

  [Ignore]
  public TrackType ValueType { get; set; }

  [Ignore]
  public int AxisIndex { get; set; }

  [Ignore]
  public AnimationTrackType Type { get; set; }

  [Ignore]
  public IList<CsabKeyframe> Keyframes { get; set; } =
    new List<CsabKeyframe>();

  [Ignore]
  public uint Duration { get; set; }

  [Ignore]
  public bool IsShort { get; set; }

  [Ignore]
  public bool IsPastVersion4 => this.parent_!.IsPastVersion4;

  [RLogic]
  private void ReadTrack_(IBinaryReader br) {
      if (this.IsPastVersion4) {
        if (this.IsShort) {
          this.ReadQuantizedV5_(br);
        } else {
          this.ReadUnquantizedV5_(br);
        }

        return;
      }

      this.Type = (AnimationTrackType) br.ReadUInt32();
      this.Keyframes = new CsabKeyframe[br.ReadUInt32()];
      var startFrame = br.ReadInt32();
      this.Duration = br.ReadUInt32();

      for (var i = 0; i < this.Keyframes.Count; ++i) {
        this.Keyframes[i] = this.Type switch {
            AnimationTrackType.LINEAR when !this.IsShort
                => ReadKeyframeLinearFloat_(br, startFrame),
            AnimationTrackType.LINEAR when this.IsShort
                => ReadKeyframeLinearShort_(br, startFrame),
            AnimationTrackType.HERMITE when !this.IsShort
                => ReadKeyframeHermiteFloat_(br, startFrame),
            AnimationTrackType.HERMITE when this.IsShort
                => ReadKeyframeHermiteShort_(br, startFrame),
            _ => throw new ArgumentOutOfRangeException()
        };
      }
    }

  [WLogic]
  private void WriteTrack_(IBinaryWriter bw) {
    if (this.IsPastVersion4) {
      if (this.IsShort) {
        this.WriteQuantizedV5_(bw);
      } else {
        this.WriteUnquantizedV5_(bw);
      }

      return;
    }

    bw.WriteUInt32((uint) this.Type);
    bw.WriteUInt32((uint) this.Keyframes.Count);
    bw.WriteInt32(0);
    bw.WriteUInt32(this.Duration);

    foreach (var keyframe in this.Keyframes) {
      switch (this.Type) {
        case AnimationTrackType.LINEAR when !this.IsShort:
          bw.WriteUInt32(keyframe.Time);
          bw.WriteSingle(keyframe.Value);
          break;
        case AnimationTrackType.LINEAR when this.IsShort:
          bw.WriteUInt16((ushort) keyframe.Time);
          bw.WriteSNorm16(keyframe.Value / MathF.PI);
          break;
        case AnimationTrackType.HERMITE when !this.IsShort:
          bw.WriteUInt32(keyframe.Time);
          bw.WriteSingle(keyframe.Value);
          bw.WriteSingle(keyframe.IncomingTangent ?? 0);
          bw.WriteSingle(keyframe.OutgoingTangent ?? 0);
          break;
        case AnimationTrackType.HERMITE when this.IsShort:
          bw.WriteUInt16((ushort) keyframe.Time);
          bw.WriteSNorm16(keyframe.Value / MathF.PI);
          bw.WriteSNorm16(keyframe.IncomingTangent ?? 0);
          bw.WriteSNorm16(keyframe.OutgoingTangent ?? 0);
          break;
        default:
          throw new ArgumentOutOfRangeException();
      }
    }
  }

  private void WriteQuantizedV5_(IBinaryWriter bw) {
    var isConstant = this.Keyframes.Count <= 1;
    bw.WriteByte((byte) (isConstant ? 1 : 0));
    bw.WriteByte(0); // Unquantized floats preserve exact values cleanly.
    bw.WriteUInt16((ushort) this.Keyframes.Count);

    if (isConstant) {
      bw.WriteSingle(this.Keyframes.Count > 0 ? this.Keyframes[0].Value : 0f);
      return;
    }

    foreach (var keyframe in this.Keyframes) {
      bw.WriteSingle(keyframe.Value);
    }
  }

  private void WriteUnquantizedV5_(IBinaryWriter bw) {
    byte rawType = this.Type switch {
        AnimationTrackType.LINEAR  => 1,
        AnimationTrackType.HERMITE => 2,
        _                          => throw new ArgumentOutOfRangeException()
    };
    bw.WriteByte(rawType);
    bw.WriteByte(0);
    bw.WriteInt16((short) this.Keyframes.Count);
    bw.WriteInt16(0);
    bw.WriteInt16((short) this.Duration);
    bw.WriteZeros(8);

    var valueScale =
        this.ValueType == TrackType.POSITION &&
        this.parent_!.TranslationScale != null
            ? this.parent_!.TranslationScale[this.AxisIndex]
            : 1f;

    foreach (var keyframe in this.Keyframes) {
      var val = valueScale != 1f ? keyframe.Value / valueScale : keyframe.Value;
      var inTan = valueScale != 1f
          ? (keyframe.IncomingTangent ?? 0) / valueScale
          : (keyframe.IncomingTangent ?? 0);
      var outTan = valueScale != 1f
          ? (keyframe.OutgoingTangent ?? 0) / valueScale
          : (keyframe.OutgoingTangent ?? 0);

      bw.WriteUInt32(keyframe.Time);
      bw.WriteSingle(val);
      if (this.Type == AnimationTrackType.HERMITE) {
        bw.WriteSingle(inTan);
        bw.WriteSingle(outTan);
      }
    }
  }

  private void ReadQuantizedV5_(IBinaryReader br) {
      var isConstant = br.ReadByte() != 0;
      var trackTypeByte = br.ReadByte();
      var keyframeCount = br.ReadUInt16();

      var isQuantized = trackTypeByte != 0;
      this.Type = isQuantized
          ? (AnimationTrackType) trackTypeByte
          : AnimationTrackType.LINEAR;

      if (isConstant) {
        var value = isQuantized
            ? ApplyScaleAndBias_(
                this.ReadRawQuantized_(br, out var scale, out var bias),
                scale,
                bias)
            : br.ReadSingle();

        this.Keyframes = [
            new CsabKeyframe {
                Time = 0,
                Value = value,
            }
        ];
        return;
      }

      this.Keyframes = new CsabKeyframe[keyframeCount];
      if (!isQuantized) {
        for (var i = 0; i < keyframeCount; ++i) {
          this.Keyframes[i] = new CsabKeyframe {
              Time = (uint) i,
              Value = br.ReadSingle(),
          };
        }

        return;
      }

      var trackScale = br.ReadSingle();
      var trackBias = br.ReadSingle();
      for (var i = 0; i < keyframeCount; ++i) {
        var raw = this.ReadRawLinearQuantized_(br);
        this.Keyframes[i] = new CsabKeyframe {
            Time = (uint) i,
            Value = ApplyScaleAndBias_(raw, trackScale, trackBias),
        };
      }
    }

  private void ReadUnquantizedV5_(IBinaryReader br) {
      var rawType = br.ReadByte();
      var isShortValue = br.ReadByte() != 0;
      var keyframeCount = br.ReadInt16();
      var startFrame = br.ReadInt16();
      var endFrame = br.ReadInt16();
      br.Position += 8;

      this.Type = rawType switch {
          1 or 3 => AnimationTrackType.LINEAR,
          2      => AnimationTrackType.HERMITE,
          _      => throw new ArgumentOutOfRangeException()
      };
      this.Duration = (uint) Math.Max(0, (int) endFrame);
      this.Keyframes = new CsabKeyframe[keyframeCount];

      var valueScale =
          this.ValueType == TrackType.POSITION &&
          this.parent_!.TranslationScale != null
              ? this.parent_!.TranslationScale[this.AxisIndex]
              : 1f;

      for (var i = 0; i < keyframeCount; ++i) {
        CsabKeyframe keyframe;
        if (isShortValue) {
          var time = (uint) (startFrame + br.ReadInt16());
          var value = br.ReadSNorm16() * MathF.PI;
          float? inTan = null;
          float? outTan = null;
          if (this.Type == AnimationTrackType.HERMITE) {
            inTan = br.ReadSNorm16() * MathF.PI;
            outTan = br.ReadSNorm16() * MathF.PI;
          }

          keyframe = new CsabKeyframe {
              Time = time,
              Value = value,
              IncomingTangent = inTan,
              OutgoingTangent = outTan,
          };
        } else {
          keyframe = this.Type switch {
              AnimationTrackType.LINEAR  => ReadKeyframeLinearFloat_(br, startFrame),
              AnimationTrackType.HERMITE => ReadKeyframeHermiteFloat_(br, startFrame),
              _                          => throw new ArgumentOutOfRangeException()
          };
        }

        if (valueScale != 1f) {
          keyframe = keyframe with {
              Value = keyframe.Value * valueScale,
              IncomingTangent = keyframe.IncomingTangent * valueScale,
              OutgoingTangent = keyframe.OutgoingTangent * valueScale,
          };
        }

        this.Keyframes[i] = keyframe;
      }
    }

  private int ReadRawQuantized_(IBinaryReader br,
                                out float scale,
                                out float bias) {
      scale = br.ReadSingle();
      bias = br.ReadSingle();
      return this.ReadRawLinearQuantized_(br);
    }

  private int ReadRawLinearQuantized_(IBinaryReader br)
    => this.ValueType switch {
        TrackType.POSITION => br.ReadUInt16(),
        TrackType.SCALE    => br.ReadInt16(),
        TrackType.ROTATION => br.ReadInt16(),
        _                  => throw new ArgumentOutOfRangeException()
    };

  private static CsabKeyframe ReadKeyframeLinearFloat_(
      IBinaryReader br,
      int startFrame)
    => new() {
        Time = (uint) (startFrame + br.ReadUInt32()),
        Value = br.ReadSingle(),
    };

  private static CsabKeyframe ReadKeyframeLinearShort_(
      IBinaryReader br,
      int startFrame)
    => new() {
        Time = (uint) (startFrame + br.ReadUInt16()),
        Value = br.ReadSNorm16() * MathF.PI,
    };

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static float ApplyScaleAndBias_(float value, float scale, float bias)
    => value * scale - bias;

  private static CsabKeyframe ReadKeyframeHermiteFloat_(IBinaryReader br,
                                                        int startFrame)
    => new CsabKeyframe {
        Time = (uint) (startFrame + br.ReadUInt32()),
        Value = br.ReadSingle(),
        IncomingTangent = br.ReadSingle(),
        OutgoingTangent = br.ReadSingle(),
    };

  private static CsabKeyframe ReadKeyframeHermiteShort_(IBinaryReader br,
                                                        int startFrame)
    => new CsabKeyframe {
        Time = (uint) (startFrame + br.ReadUInt16()),
        Value = br.ReadSNorm16() * MathF.PI,
        IncomingTangent = br.ReadSNorm16(),
        OutgoingTangent = br.ReadSNorm16(),
    };
}