using System.Numerics;

using fin.math;
using fin.schema;

using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.cmb.skl;

[BinarySchema]
public sealed partial class Bone : IBinaryConvertible {
  [InjectFromContext]
  private Version version_ { get; set; }

  // Because only 12 bits are used, 4095 is the max bone count. (In
  // versions > OoT3D anyway)
  private ushort flags;

  [Ignore]
  public ushort id => (ushort) (this.flags & 0xFFF); // Get boneID

  /// <summary>
  ///   Whether this bone compensates for its parent's scale (flag bit 12 /
  ///   0x1000, verified in MM3D and LM3D code.bin: tst r0, #0x1000).
  ///   The upper 3 bits (0x2000, 0x4000, 0x8000) are unused across all 6,658
  ///   checked .cmb files across OoT3D, MM3D, Ever Oasis, and LM3D.
  /// </summary>
  [Ignore]
  public bool isSegmentScaleCompensate => this.flags.GetBit(12);

  public short parentId;

  public Vector3 scale { get; set; }
  public Vector3 rotation { get; set; }
  public Vector3 translation { get; set; }

  /// <summary>
  ///   Hash of the bone name (GrezzoHashUtil.HashName), used by
  ///   GetBoneIndexByName in versions > OoT3D (verified in LM3D 0x3EA904).
  /// </summary>
  [RIf(nameof(version_), IfCompare.Greater, Version.OCARINA_OF_TIME_3D)]
  public uint? nameHash;
}