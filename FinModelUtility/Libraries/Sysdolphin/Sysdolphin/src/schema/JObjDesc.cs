using schema.binary;
using schema.binary.attributes;

using sysdolphin.schema.animation;

namespace sysdolphin.schema;

/// <summary>
///   Scene object.
/// 
///   Shamelessly stolen from:
///   https://github.com/Ploaj/HSDLib/blob/1a03d63a35376adc79a0a7495a389ea1a9dc4226/HSDRaw/Common/HSD_SOBJ.cs#L7
/// </summary>
[BinarySchema]
public sealed partial class JObjDesc : IBinaryDeserializable {
  public uint RootJObjOffset { get; set; }
  public uint JointAnimationsOffset { get; set; }
  public uint MaterialAnimationsOffset { get; set; }
  public uint ShapeAnimationsOffset { get; set; }

  [RAtPointerOrNull(nameof(RootJObjOffset))]
  public JObj? RootJObj { get; private set; }

  [RAtPointerOrNull(nameof(JointAnimationsOffset))]
  [RPointersToElements<uint>]
  [UntilSentinel(0u)]
  public AnimJoint[]? JointAnimations { get; private set; }
}