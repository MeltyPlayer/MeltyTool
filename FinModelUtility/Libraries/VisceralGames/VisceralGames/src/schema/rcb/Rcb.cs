using System.Numerics;

using schema.binary;
using schema.binary.attributes;

namespace visceral.schema.rcb;

[BinarySchema]
public partial class Rcb : IBinaryDeserializable {
  [SkipToPosition(8)]
  public uint MainBnkId { get; set; }

  public const float SCALE = 100;

  [SkipToPosition(24)]
  private uint SkeletonCount { get; set; }

  private uint DataOffset { get; set; }

  [RAtPointer(nameof(DataOffset))]
  [RElementCount(nameof(SkeletonCount))]
  private Skeleton[] skeletons_;

  [Ignore]
  public IReadOnlyList<Skeleton> Skeletons => this.skeletons_;

  [BinarySchema]
  public sealed partial class Skeleton : IBinaryDeserializable {
    public uint BnkId { get; private set; }

    private uint SkeletonNameOffset { get; set; }
    private uint BoneCount { get; set; }
    private uint BoneIdTableOffset { get; set; }
    private uint BoneStart { get; set; }
    private uint UkwTableOffset { get; set; }

    [RAtPointer(nameof(SkeletonNameOffset))]
    [NullTerminated]
    public string SkeletonName { get; private set; }

    [RAtPointer(nameof(BoneIdTableOffset))]
    [RElementCount(nameof(BoneCount))]
    private BoneParentIdEntry_[] BoneParentEntries { get; set; }

    [Ignore]
    public IReadOnlyList<int> BoneParentIdMap
      => Array.ConvertAll(this.BoneParentEntries, e => e.ParentId);

    [RAtPointer(nameof(BoneStart))]
    [RElementCount(nameof(BoneCount))]
    private Bone[] bones_;

    [Ignore]
    public IReadOnlyList<Bone> Bones => this.bones_;

    [BinarySchema]
    [FixedSize(16)]
    private sealed partial class BoneParentIdEntry_ : IBinaryDeserializable {
      public int ParentId { get; private set; }
    }
  }

  [BinarySchema]
  public sealed partial class Bone : IBinaryConvertible {
    public Matrix4x4 Matrix { get; set; }
  }
}