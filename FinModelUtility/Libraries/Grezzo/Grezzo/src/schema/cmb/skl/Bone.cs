using System.Numerics;

using fin.math;
using fin.schema;

using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.cmb.skl;

[BinarySchema]
public sealed partial class Bone : IBinaryDeserializable {
  [InjectIntoContext]
  private Version version_ { get; set; }

  // Because only 12 bits are used, 4095 is the max bone count. (In
  // versions > OoT3D anyway)
  private ushort flags;

  [Ignore]
  public ushort id => (ushort) (this.flags & 0xFFF); // Get boneID

  // M-1:
  // Other 4 bits are probably more flags, but they're not used in any of
  // the three games
  // Though I probably missed a few compressed files. It's most likely
  // these flags below:
  // IsSegmentScaleCompensate, IsCompressible, IsNeededRendering, HasSkinningMatrix
  [Ignore]
  public bool hasSkinningMatrix => this.flags.GetBit(4);

  public short parentId;

  public Vector3 scale { get; set; }
  public Vector3 rotation { get; set; }
  public Vector3 translation { get; set; }

  [Ignore]
  private bool HasUnk => this.version_ > Version.OCARINA_OF_TIME_3D;

  [Unknown]
  [RIf(nameof(HasUnk))]
  public uint? unk0;
}