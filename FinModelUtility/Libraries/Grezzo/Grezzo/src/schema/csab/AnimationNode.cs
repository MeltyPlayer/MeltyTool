using System.Collections.Generic;
using System.Linq;

using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.csab;

[BinarySchema]
[PositionScope]
public sealed partial class AnimationNode(Csab parent) : IBinaryDeserializable {
  private readonly string magic_ = "anod";

  public ushort BoneIndex { get; set; }

  [PadStart(1)]
  [IntegerFormat(SchemaIntegerType.BYTE)]
  private bool isShort_;

  [SequenceLength(3)]
  private ushort[] translationOffsets_;

  [SequenceLength(3)]
  private ushort[] rotationOffsets_;

  [SequenceLength(3)]
  private ushort[] scaleOffsets_;

  private readonly ushort endMarker_ = 0x00;

  [Ignore]
  public IReadOnlyList<CsabTrack> TranslationAxes { get; } = Enumerable.Range(0, 3)
      .Select(axisIndex => new CsabTrack(parent, TrackType.POSITION, axisIndex))
      .ToArray();

  [Ignore]
  public IReadOnlyList<CsabTrack> RotationAxes { get; } = Enumerable.Range(0, 3)
      .Select(axisIndex => new CsabTrack(parent, TrackType.ROTATION, axisIndex))
      .ToArray();

  [Ignore]
  public IReadOnlyList<CsabTrack> ScaleAxes { get; } = Enumerable.Range(0, 3)
      .Select(axisIndex => new CsabTrack(parent, TrackType.SCALE, axisIndex))
      .ToArray();

  [Ignore]
  public bool IsPastVersion4 => parent.IsPastVersion4;

  [ReadLogic]
  private void ReadTracks_(IBinaryReader br) {
    ReadAxes_(br, this.TranslationAxes, this.translationOffsets_);
    ReadAxes_(br, this.RotationAxes, this.rotationOffsets_);
    ReadAxes_(br, this.ScaleAxes, this.scaleOffsets_);
  }

  private void ReadAxes_(IBinaryReader br,
                         IReadOnlyList<CsabTrack> axes,
                         ushort[] offsets) {
    for (var i = 0; i < axes.Count; ++i) {
      var axis = axes[i];
      axis.IsShort = this.isShort_;

      var offset = offsets[i];
      if (offset != 0) {
        br.ScopedReadAt(offset, () => axis.Read(br));
      }
    }
  }
}