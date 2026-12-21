using schema.binary;
using schema.binary.attributes;

using sysdolphin.schema.animation;

namespace sysdolphin.schema.melee;

[BinarySchema]
public sealed partial class GrMapGObj : IBinaryDeserializable {
  public uint RootJObjOffset { get; set; }
  public uint JointAnimationsOffset { get; set; }
  public uint MaterialAnimationsOffset { get; set; }
  public uint ShapeAnimationsOffset { get; set; }

  [ElementCount(0x24)]
  public byte[] Unk { get; set; }

  [RAtPointerOrNull(nameof(RootJObjOffset))]
  public JObj? RootJObj { get; private set; }

  [RAtPointerOrNull(nameof(JointAnimationsOffset))]
  [RPointersToElements<uint>]
  [UntilSentinel(0u)]
  public AnimJoint[]? JointAnimations { get; private set; }
}