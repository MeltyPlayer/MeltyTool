using System.Collections.Generic;

using fin.schema;
using fin.util.asserts;

using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.csab;

[BinarySchema]
[BasePositionScope]
[ProvideToContext]
[WEmitDeferredAtEnd("anods")]
public sealed partial class Csab : IBinaryConvertible {
  private readonly string magic_ = "csab";

  [WSizeOfBasePositionScope]
  private uint size_;

  // Subversion?
  public uint Version { get; set; }

  [Ignore]
  public bool IsPastVersion4 => this.Version > 4;

  private readonly uint unk0_ = 0x00;

  [RIf(nameof(IsPastVersion4))]
  [ElementCount(3)]
  public float[]? TranslationScale { get; private set; }

  // Num animations?
  private readonly uint numAnimations_ = 0x01;

  // Location?
  [WPointerTo(nameof(paddingZeros_))]
  private uint animationOffset_;

  [RPosition]
  private long animationBasePos_;

  private readonly uint[] paddingZeros_ = [0, 0, 0, 0];

  public uint Duration { get; set; }

  // Jasper and M-1 believe this is loop mode, where 0 is a non-looping and
  // 1 is looping. But this doesn't seem to actually correlate with the
  // animations you'd expect to be looping vs. non-looping?
  private uint loopMode_;

  [WElementCountOf(nameof(animationNodes_))]
  private uint anodCount_;

  [WElementCountOf(nameof(boneToAnimationTable_))]
  private uint boneCount_;

  // Jasper: This appears to be an inverse of the bone index in each array,
  // probably for fast binding?
  [RElementCount(nameof(boneCount_))]
  private short[] boneToAnimationTable_;

  // TODO(jstpierre): This doesn't seem like a Grezzo thing to do.
  [AlignStart(0x04)]
  [RElementCount(nameof(anodCount_))]
  [PointersToElements(IntegerType.UInt32, Base = nameof(animationBasePos_))]
  [WDeferTo("anods")]
  private AnimationNode[] animationNodes_;

  [Ignore]
  private Dictionary<int, AnimationNode>? boneIndexToAnimationNode_;

  [Ignore]
  public IReadOnlyDictionary<int, AnimationNode> BoneIndexToAnimationNode
    => this.boneIndexToAnimationNode_ ??= this.BuildBoneIndexMap_();

  private Dictionary<int, AnimationNode> BuildBoneIndexMap_() {
    Asserts.True(this.anodCount_ <= this.boneCount_);

    var map = new Dictionary<int, AnimationNode>();
    for (var b = 0; b < this.boneCount_; ++b) {
      var anodIndex = this.boneToAnimationTable_[b];
      if (anodIndex != -1) {
        map[b] = this.animationNodes_[anodIndex];
      }
    }

    return map;
  }
}