using fin.schema;

using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.cmb;

[BinarySchema]
[Magic("cmb ")]
public sealed partial class CmbHeader : IBinaryConvertible, IChildOf<Cmb> {
  public Cmb Parent { get; set; }

  [WSizeOfStream]
  public uint fileSize { get; private set; }

  public Version version { get; private set; }
  private readonly int unkZero_ = 0;

  [CharCount(16)]
  public string name { get; private set; }

  public uint faceIndicesCount { get; private set; }

  [WPointerTo(nameof(Parent.skl))]
  public uint sklOffset { get; private set; }

  [Ignore]
  private bool SupportsQtrs_ => this.version.SupportsQtrs();

  [Ignore]
  private uint? qtrsOffset_;

  [RLogic]
  private void ReadQtrsOffset_(IBinaryReader br) {
    this.qtrsOffset_ = this.SupportsQtrs_ ? br.ReadUInt32() : null;
  }

  [WLogic]
  private void WriteQtrsOffset_(IBinaryWriter bw) {
    if (this.SupportsQtrs_) {
      bw.WritePointerToLabel(IntegerType.UInt32, this.Parent.QtrsLabel);
    }
  }

  [Ignore]
  public uint qtrsOffset => this.qtrsOffset_ ?? 0;

  [WPointerTo(nameof(Parent.mats))]
  public uint matsOffset { get; private set; }

  [WPointerTo(nameof(Parent.tex))]
  public uint texOffset { get; private set; }

  [WPointerTo(nameof(Parent.sklm))]
  public uint sklmOffset { get; private set; }

  [WPointerTo(nameof(Parent.luts))]
  public uint lutsOffset { get; private set; }

  [WPointerTo(nameof(Parent.vatr))]
  public uint vatrOffset { get; private set; }

  [Ignore]
  public uint faceIndicesOffset { get; private set; }

  [Ignore]
  public uint textureDataOffset { get; private set; }

  [RLogic]
  private void ReadTailOffsets_(IBinaryReader br) {
    this.faceIndicesOffset = br.ReadUInt32();
    this.textureDataOffset = br.ReadUInt32();
  }

  [WLogic]
  private void WriteTailOffsets_(IBinaryWriter bw) {
    bw.WritePointerToLabel(IntegerType.UInt32, this.Parent.FaceIndicesLabel);
    if (this.Parent.HasTextureData) {
      bw.WritePointerToLabel(IntegerType.UInt32, this.Parent.TextureDataLabel);
    } else {
      bw.WriteUInt32(0);
    }
  }

  [RIf(nameof(version), IfCompare.Greater, Version.OCARINA_OF_TIME_3D)]
  private uint? unk0_;

  [Unknown]
  [Ignore]
  public uint unk0 => this.unk0_ ?? 0;
}