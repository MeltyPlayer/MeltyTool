using fin.schema;

using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.cmb.luts;

[BinarySchema]
public sealed partial class LutSet : IBinaryConvertible {
  [InjectFromContext]
  private Version version_ { get; set; }

  /// <summary>
  ///   Curve flags (uint in OoT3D, e.g. 0x10102; ushort in versions > OoT3D).
  /// </summary>
  [Ignore]
  public uint BitFlags { get; set; }

  [Ignore]
  public int Start { get; set; }

  [Ignore]
  public int End { get; set; }

  /// <summary>
  ///   Header float at +0x08 in versions > OoT3D; always 1.0f across all 3,522
  ///   checked MM3D/Ever Oasis/LM3D LUTs.
  /// </summary>
  [Unknown]
  [Ignore]
  public float? unk1 { get; set; }

  /// <summary>
  ///   Header float at +0x0C in versions > OoT3D; always 0.0f across all 3,522
  ///   checked MM3D/Ever Oasis/LM3D LUTs.
  /// </summary>
  [Unknown]
  [Ignore]
  public float? unk2 { get; set; }

  [Ignore]
  private uint KeyframeCount_ => (uint) this.Keyframes.Length;

  [RLogic]
  private void ReadHeader_(IBinaryReader br) {
    if (this.version_ == Version.OCARINA_OF_TIME_3D) {
      this.BitFlags = br.ReadUInt32();
      var count = br.ReadUInt32();
      this.Start = br.ReadInt32();
      this.End = br.ReadInt32();
      this.unk1 = null;
      this.unk2 = null;
      this.Keyframes = new LutKeyframe[count];
    } else {
      this.BitFlags = br.ReadUInt16();
      var count = br.ReadUInt16();
      this.Start = br.ReadInt16();
      this.End = br.ReadInt16();
      this.unk1 = br.ReadSingle();
      this.unk2 = br.ReadSingle();
      this.Keyframes = new LutKeyframe[count];
    }
  }

  [WLogic]
  private void WriteHeader_(IBinaryWriter bw) {
    if (this.version_ == Version.OCARINA_OF_TIME_3D) {
      bw.WriteUInt32(this.BitFlags);
      bw.WriteUInt32((uint) this.Keyframes.Length);
      bw.WriteInt32(this.Start);
      bw.WriteInt32(this.End);
    } else {
      bw.WriteUInt16((ushort) this.BitFlags);
      bw.WriteUInt16((ushort) this.Keyframes.Length);
      bw.WriteInt16((short) this.Start);
      bw.WriteInt16((short) this.End);
      bw.WriteSingle(this.unk1 ?? 1f);
      bw.WriteSingle(this.unk2 ?? 0f);
    }
  }

  [RElementCount(nameof(KeyframeCount_))]
  public LutKeyframe[] Keyframes { get; set; } = [];
}