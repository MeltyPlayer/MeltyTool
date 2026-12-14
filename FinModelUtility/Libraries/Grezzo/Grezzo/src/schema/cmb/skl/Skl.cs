using fin.schema;

using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.cmb.skl;

[BinarySchema]
[Magic("skl ")]
[BasePositionScope]
public sealed partial class Skl : IBinaryConvertible {
  [WSizeOfBasePositionScope]
  private uint chunkSize_;

  [WElementCountOf(nameof(bones))]
  private uint boneCount_;

  // M-1: Only value found is "2", possibly "IsTranslateAnimationEnabled"
  // flag (I can't find a change in-game)
  [Unknown]
  public uint unkFlags;

  [RElementCount(nameof(boneCount_))]
  public Bone[] bones { get; set; }
}