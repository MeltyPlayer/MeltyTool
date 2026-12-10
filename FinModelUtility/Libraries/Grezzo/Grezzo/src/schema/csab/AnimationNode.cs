using System.Collections.Generic;
using System.Linq;

using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.csab;

[BinarySchema]
[PositionScope]
public sealed partial class AnimationNode
    : IBinaryDeserializable, IChildOf<Csab> {
  public Csab Parent { get; set; }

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
  public IReadOnlyList<CsabTrack> TranslationAxes { get; private set; }

  [Ignore]
  public IReadOnlyList<CsabTrack> RotationAxes { get; private set; }

  [Ignore]
  public IReadOnlyList<CsabTrack> ScaleAxes { get; private set; }

  [Ignore]
  public bool IsPastVersion4 => this.Parent.IsPastVersion4;

  [ReadLogic]
  private void ReadTracks_(IBinaryReader br) {
    this.TranslationAxes = ReadAxes_(br, TrackType.POSITION, this.translationOffsets_);
    this.RotationAxes = ReadAxes_(br, TrackType.ROTATION, this.rotationOffsets_);
    this.ScaleAxes = ReadAxes_(br, TrackType.SCALE, this.scaleOffsets_);
  }

  private CsabTrack[] ReadAxes_(IBinaryReader br,
                                TrackType trackType,
                                ushort[] offsets) {
    var axes = new CsabTrack[offsets.Length];
    for (var i = 0; i < offsets.Length; ++i) {
      var axis = new CsabTrack(this.Parent, trackType, i) {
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