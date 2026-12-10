using fin.schema;
using fin.util.strings;

using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.cmb;

[BinarySchema]
public sealed partial class CmbHeader : IBinaryDeserializable {
  private readonly string magic_ = "cmb" + AsciiUtil.GetChar(0x20);
  public uint fileSize { get; private set; }
  public Version version { get; private set; }
  private readonly int unkZero_ = 0;

  [StringLength(16)]
  public string name { get; private set; }

  public uint faceIndicesCount { get; private set; }
  public uint sklOffset { get; private set; }

  [Ignore]
  private bool SupportsQtrs_ => this.version.SupportsQtrs();

  [RIf(nameof(SupportsQtrs_))]
  private uint? qtrsOffset_;

  [Ignore]
  public uint qtrsOffset => this.qtrsOffset_ ?? 0;

  public uint matsOffset { get; private set; }
  public uint texOffset { get; private set; }
  public uint sklmOffset { get; private set; }
  public uint lutsOffset { get; private set; }
  public uint vatrOffset { get; private set; }
  public uint faceIndicesOffset { get; private set; }
  public uint textureDataOffset { get; private set; }

  [Ignore]
  private bool IsPastOot3d_ => this.version > Version.OCARINA_OF_TIME_3D;

  [RIf(nameof(IsPastOot3d_))]
  private uint? unk0_;

  [Unknown]
  [Ignore]
  public uint unk0 => this.unk0_ ?? 0;
}