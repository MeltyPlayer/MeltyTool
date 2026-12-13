using System.Collections.Generic;
using System.Linq;

using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.csab;

[BinarySchema]
[BasePositionScope]
public sealed partial class AnimationNode : IBinaryConvertible {
  [InjectFromContext]
  private Csab parent_ { get; set; }

  private readonly string magic_ = "anod";

  public ushort BoneIndex { get; set; }

  [PadStart(1)]
  [IntegerFormat(IntegerType.Byte)]
  private bool isShort_;

  [Ignore]
  private ushort[] translationOffsets_ = new ushort[3];

  [Ignore]
  private ushort[] rotationOffsets_ = new ushort[3];

  [Ignore]
  private ushort[] scaleOffsets_ = new ushort[3];

  [Ignore]
  public IReadOnlyList<CsabTrack> TranslationAxes { get; private set; } = [];

  [Ignore]
  public IReadOnlyList<CsabTrack> RotationAxes { get; private set; } = [];

  [Ignore]
  public IReadOnlyList<CsabTrack> ScaleAxes { get; private set; } = [];

  [Ignore]
  public bool IsPastVersion4 => this.parent_.IsPastVersion4;

  [RLogic]
  private void ReadTracks_(IBinaryReader br) {
    this.translationOffsets_ = br.ReadUInt16s(3);
    this.rotationOffsets_ = br.ReadUInt16s(3);
    this.scaleOffsets_ = br.ReadUInt16s(3);
    br.ReadUInt16(); // endMarker_

    this.TranslationAxes = ReadAxes_(br, TrackType.POSITION, this.translationOffsets_);
    this.RotationAxes = ReadAxes_(br, TrackType.ROTATION, this.rotationOffsets_);
    this.ScaleAxes = ReadAxes_(br, TrackType.SCALE, this.scaleOffsets_);
  }

  [WLogic]
  private void WriteTracks_(IBinaryWriter bw) {
    var translationLabels = CreateTrackLabels_(bw, this.TranslationAxes);
    var rotationLabels = CreateTrackLabels_(bw, this.RotationAxes);
    var scaleLabels = CreateTrackLabels_(bw, this.ScaleAxes);
    bw.WriteUInt16(0);

    EmitTracks_(bw, this.TranslationAxes, translationLabels);
    EmitTracks_(bw, this.RotationAxes, rotationLabels);
    EmitTracks_(bw, this.ScaleAxes, scaleLabels);
  }

  private static WriterLabel?[] CreateTrackLabels_(
      IBinaryWriter bw,
      IReadOnlyList<CsabTrack> axes) {
    var labels = new WriterLabel?[3];
    for (var i = 0; i < 3; ++i) {
      if (i < axes.Count && axes[i].Keyframes.Count > 0) {
        var label = bw.CreateLabel();
        labels[i] = label;
        bw.WritePointerToLabel(IntegerType.UInt16, label);
      } else {
        bw.WriteUInt16(0);
      }
    }

    return labels;
  }

  private static void EmitTracks_(
      IBinaryWriter bw,
      IReadOnlyList<CsabTrack> axes,
      WriterLabel?[] labels) {
    for (var i = 0; i < 3; ++i) {
      if (labels[i] is { } label) {
        bw.MarkLabel(label);
        axes[i].Write(bw);
      }
    }
  }

  private CsabTrack[] ReadAxes_(IBinaryReader br,
                                TrackType trackType,
                                ushort[] offsets) {
    var axes = new CsabTrack[offsets.Length];
    for (var i = 0; i < offsets.Length; ++i) {
      var axis = new CsabTrack {
          ValueType = trackType,
          AxisIndex = i,
          IsShort = this.isShort_,
      };
      axes[i] = axis;

      var offset = offsets[i];
      if (offset != 0) {
        br.ScopedReadAt(offset, () => axis.Read(br));
      }
    }
    return axes;
  }
}