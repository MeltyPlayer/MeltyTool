using schema.binary;
using schema.binary.attributes;

namespace modl.schema.anim.bw2;

[BinarySchema]
[PadEnd(4)]
public sealed partial class Bw2AnimBone : IBwAnimBone, IBinaryConvertible {
  public string GetIdentifier() => this.Name;

  [CharCount(16)]
  public string Name { get; set; } = "";

  public uint PositionKeyframeCount { get; set; }
  public uint RotationKeyframeCount { get; set; }

  private readonly ulong padding0_ = 0;
  public float XPosDelta { get; set; }
  public float YPosDelta { get; set; }
  public float ZPosDelta { get; set; }
  public float XPosMin { get; set; }
  public float YPosMin { get; set; }
  public float ZPosMin { get; set; }
  private readonly uint padding1_ = 0;
}