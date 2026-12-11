using fin.math;

using schema.binary;
using schema.binary.attributes;

namespace sm64ds.schema.bmd;

/// <summary>
///   Shamelessly stolen from:
///   https://kuribo64.net/get.php?id=KBNyhM0kmNiuUBb3
/// </summary>
[BinarySchema]
public sealed partial class Bone : IBinaryDeserializable {
  public uint Id { get; set; }

  private uint nameOffset_;

  [RAtPointer(nameof(nameOffset_))]
  [NullTerminated]
  public string Name { get; set; }

  public short OffsetToParentBone { get; set; }

  [IntegerFormat(SchemaIntegerType.UInt16)]
  public bool HasChildren { get; set; }

  public int OffsetToNextSiblingBone { get; set; }

  public FixedPointVector3 Scale { get; set; }

  public EulerDegreesVector3 Rotation { get; set; }
  private readonly short padding_ = 0;

  public FixedPointVector3 Translation { get; set; }

  private uint displayListMaterialPairCount_;
  private uint materialIdsOffset_;
  private uint displayListIdsOffset_;

  public uint Parameters { get; set; }

  [Ignore]
  public bool Billboard => this.Parameters.GetBit(0);

  [RElementCount(nameof(displayListMaterialPairCount_))]
  [RAtPointer(nameof(materialIdsOffset_))]
  public byte[] MaterialIds { get; set; }

  [RElementCount(nameof(displayListMaterialPairCount_))]
  [RAtPointer(nameof(displayListIdsOffset_))]
  public byte[] DisplayListIds { get; set; }
}