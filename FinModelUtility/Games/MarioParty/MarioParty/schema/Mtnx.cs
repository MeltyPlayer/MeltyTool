using System;

using fin.schema;

using schema.binary;
using schema.binary.attributes;

namespace mp64.schema;

/// <summary>
///   Shamelessly stolen from:
///   https://github.com/PartyPlanner64/PartyPlanner64/blob/980d043217823d0e5901ee93d3a50e36f728db10/packages/lib/models/MTNX.ts
/// </summary>
[BinarySchema]
[Magic("MTNX")]
public sealed partial class Mtnx : IBinaryDeserializable {
  [Unknown]
  private uint unk0_;

  private ushort trackCount_;
  public ushort FrameCount { get; private set; }

  [RIf(nameof(trackCount_), IfCompare.NotEqual, (ushort) 0)]
  private uint? dsOffset_;

  [RIf(nameof(trackCount_), IfCompare.NotEqual, (ushort) 0)]
  private uint? keyframesOffset_;

  [RIf(nameof(trackCount_), IfCompare.NotEqual, (ushort) 0)]
  private uint? dataOffset_;

  [RIf(nameof(trackCount_), IfCompare.NotEqual, (ushort) 0)]
  [RElementCount(nameof(trackCount_))]
  private MtnxTrack[]? tracks_;

  [Ignore]
  public uint DsOffset => this.dsOffset_ ?? 0;

  [Ignore]
  public uint KeyframesOffset => this.keyframesOffset_ ?? 0;

  [Ignore]
  public uint DataOffset => this.dataOffset_ ?? 0;

  [Ignore]
  public MtnxTrack[] Tracks => this.tracks_ ?? [];
}

[BinarySchema]
public sealed partial class MtnxTrack : IBinaryDeserializable, IChildOf<Mtnx> {
  public Mtnx Parent { get; set; }

  private uint offset_;

  [RAtPointer(nameof(offset_))]
  public MtnxTrackData Data { get; } = new();
}

public enum MtnxDimension : byte {
  X = 0x45,
  Y = 0x46,
  Z = 0x47,
}

public enum MtnxTrackType : byte {
  POSITION = 0x17,
  ROTATION = 0x4c,
  SCALE = 0x1b,
}

public enum MtnxInterpolationType : byte {
  CUBIC = (byte) '#',
  LINEAR = (byte) 'I',
}

[BinarySchema]
public sealed partial class MtnxTrackData
    : IBinaryDeserializable, IChildOf<MtnxTrack> {
  public MtnxTrack Parent { get; set; }

  public MtnxTrackType Type { get; set; }
  public MtnxDimension Dimension { get; set; }
  public MtnxInterpolationType InterpolationType { get; set; }

  [Unknown]
  public byte Unk1 { get; set; }

  [Unknown]
  public ushort Unk2 { get; set; }

  private ushort frameCount_;

  [Unknown]
  public byte Unk3 { get; set; }

  public byte WeirdObjIndex { get; set; }

  private ushort keyframesIndex_;
  private ushort dataIndex_;

  private ushort keyframeCount_;

  [Ignore]
  public (ushort frame, float value, float? tangentIn, float? tangentOut)[]
      Keyframes { get; private set; } = [];

  [RLogic]
  private void ReadData_(IBinaryReader br) {
    var keyframeTimes
        = br.ScopedReadAt(
            this.Parent.Parent.KeyframesOffset + 2 * this.keyframesIndex_,
            () => br.ReadUInt16s(this.keyframeCount_));

    this.Keyframes
        = new (ushort frame, float value, float? tangentIn, float? tangentOut)[
            this.keyframeCount_];

    switch (this.InterpolationType) {
      case MtnxInterpolationType.LINEAR: {
        var values = br.ScopedReadAt(
            this.Parent.Parent.DataOffset + 4 * this.dataIndex_,
            () => br.ReadSingles(this.keyframeCount_));
        for (var i = 0; i < this.keyframeCount_; ++i) {
          this.Keyframes[i] = (keyframeTimes[i], values[i], null, null);
        }
        break;
      }
      case MtnxInterpolationType.CUBIC: {
        var values = br.ScopedReadAt(
            this.Parent.Parent.DataOffset + 4 * this.dataIndex_,
            () => br.ReadVector3s(this.keyframeCount_));
        // Per-segment tangents in MTNX: keyframes[k - 1].Y = out-tangent at k - 1,
        // keyframes[k - 1].Z = in-tangent at k (keyframes[^1].Y/Z are unused by N64).
        for (var i = 0; i < this.keyframeCount_; ++i) {
          float? tangentIn = i > 0 ? values[i - 1].Z : null;
          float? tangentOut = i < this.keyframeCount_ - 1 ? values[i].Y : null;
          this.Keyframes[i]
              = (keyframeTimes[i], values[i].X, tangentIn, tangentOut);
        }
        break;
      }
      default: {
        throw new NotSupportedException(
            $"Unsupported MTNX interpolation type: 0x{(byte) this.InterpolationType:X2}");
      }
    }
  }
}