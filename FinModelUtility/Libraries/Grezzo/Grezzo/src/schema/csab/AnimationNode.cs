using System.Collections.Generic;
using System.Linq;

using schema.binary;

namespace grezzo.schema.csab;

public sealed class AnimationNode(Csab parent) : IBinaryDeserializable {
  public ushort BoneIndex { get; set; }

  public IReadOnlyList<CsabTrack> TranslationAxes { get; } = Enumerable.Range(0, 3)
      .Select(axisIndex => new CsabTrack(parent, TrackType.POSITION, axisIndex))
      .ToArray();

  public IReadOnlyList<CsabTrack> RotationAxes { get; } = Enumerable.Range(0, 3)
      .Select(axisIndex => new CsabTrack(parent, TrackType.ROTATION, axisIndex))
      .ToArray();

  public IReadOnlyList<CsabTrack> ScaleAxes { get; } = Enumerable.Range(0, 3)
      .Select(axisIndex => new CsabTrack(parent, TrackType.SCALE, axisIndex))
      .ToArray();

  public bool IsPastVersion4 => parent.IsPastVersion4;

  public void Read(IBinaryReader br) {
      var basePosition = br.Position;

      br.AssertString("anod");

      this.BoneIndex = br.ReadUInt16();

      br.ReadByte();
      var isShort = br.ReadByte() != 0;

      foreach (var translationAxis in this.TranslationAxes) {
        translationAxis.IsShort = isShort;

        var offset = br.ReadUInt16();
        if (offset != 0) {
          br.ScopedReadAt(basePosition + offset, () => translationAxis.Read(br));
        }
      }

      foreach (var rotationAxis in this.RotationAxes) {
        rotationAxis.IsShort = isShort;

        var offset = br.ReadUInt16();
        if (offset != 0) {
          br.ScopedReadAt(basePosition + offset, () => rotationAxis.Read(br));
        }
      }

      foreach (var scaleAxis in this.ScaleAxes) {
        scaleAxis.IsShort = isShort;

        var offset = br.ReadUInt16();
        if (offset != 0) {
          br.ScopedReadAt(basePosition + offset, () => scaleAxis.Read(br));
        }
      }

      br.AssertUInt16(0x00);
    }
}