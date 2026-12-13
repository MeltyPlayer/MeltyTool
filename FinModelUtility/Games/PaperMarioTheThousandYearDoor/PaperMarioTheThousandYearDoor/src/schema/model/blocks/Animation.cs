using schema.binary;
using schema.binary.attributes;

namespace ttyd.schema.model.blocks;

/// <summary>
///   Shamelessly stolen from:
///   https://github.com/PistonMiner/ttyd-tools/blob/master/ttyd-tools/docs/MarioSt_AnimGroupBase.bt#L395
/// </summary>
[BinarySchema]
public sealed partial class Animation : IBinaryDeserializable {
  [CharCount(16)]
  public string Name { get; set; }

  [PadStart(0x40 - 16 - 4)]
  private uint dataOffset_;

  [RAtPointerOrNull(nameof(dataOffset_))]
  public AnimationData? Data { get; set; }
}