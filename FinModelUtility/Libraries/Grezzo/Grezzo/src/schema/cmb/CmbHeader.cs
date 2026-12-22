using fin.schema;

using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.cmb;

internal enum CmbLabel {
  Qtrs,
  FaceIndices,
  TextureData,
}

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
      bw.WritePointerToLabel(IntegerType.UInt32, CmbLabel.Qtrs);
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

  [WPointerToLabel(CmbLabel.FaceIndices)]
  public uint faceIndicesOffset { get; private set; }

  [WPointerToLabelOrNull(CmbLabel.TextureData, NullIfNot = nameof(Parent.HasTextureData))]
  public uint textureDataOffset { get; private set; }

  [RIf(nameof(version), IfCompare.Greater, Version.OCARINA_OF_TIME_3D)]
  private uint? unk0_;

  /// <summary>
  ///   Reserved/unused field present in versions > OoT3D. Always 0 across all
  ///   5,270 MM3D/LM3D/Ever Oasis .cmb files and never read by CmbRes::Init.
  /// </summary>
  [Unknown]
  [Ignore]
  public uint unk0 => this.unk0_ ?? 0;
}