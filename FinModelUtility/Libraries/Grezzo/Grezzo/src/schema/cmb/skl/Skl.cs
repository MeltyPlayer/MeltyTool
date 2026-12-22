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

  // Always 0x0 or 0x2 across all 6,658 .cmb files (OoT3D/MM3D/LM3D/EO).
  // In MM3D/LM3D/EO, models with multi-bone SegmentScaleCompensate (flag 0x1000)
  // have unkFlags == 0, while models with unkFlags == 2 never set 0x1000.
  // Unused at runtime in OoT3D/MM3D/LM3D code.bin (only boneCount_ is read).
  [Unknown]
  public uint unkFlags;

  [RElementCount(nameof(boneCount_))]
  public Bone[] bones { get; set; }
}