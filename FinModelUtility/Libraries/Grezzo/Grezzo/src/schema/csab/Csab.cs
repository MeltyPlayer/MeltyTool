using System.Collections.Generic;

using fin.schema;
using fin.util.asserts;

using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.csab;

[BinarySchema]
[PositionOrigin]
[ProvideFromContext]
public sealed partial class Csab : IBinaryDeserializable {
  private readonly string magic_ = "csab";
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
  private uint animationOffset_;

  private readonly uint[] paddingZeros_ = [0, 0, 0, 0];

  public uint Duration { get; set; }

  // Jasper and M-1 believe this is loop mode, where 0 is a non-looping and
  // 1 is looping. But this doesn't seem to actually correlate with the
  // animations you'd expect to be looping vs. non-looping?
  private uint loopMode_;

  private uint anodCount_;
  private uint boneCount_;

  // Jasper: This appears to be an inverse of the bone index in each array,
  // probably for fast binding?
  [RElementCount(nameof(boneCount_))]
  private short[] boneToAnimationTable_;

  // TODO(jstpierre): This doesn't seem like a Grezzo thing to do.
  [AlignStart(0x04)]
  [RElementCount(nameof(anodCount_))]
  [RPointersToElements(SchemaIntegerType.UInt32, Base = nameof(animationOffset_))]
  private AnimationNode[] animationNodes_;

  [Ignore]
  public Dictionary<int, AnimationNode>
      BoneIndexToAnimationNode { get; set; } = new();

  [Unknown]
  [RLogic]
  private void MapAnimationNodes_(IBinaryReader _) {
    Asserts.True(this.anodCount_ <= this.boneCount_);

    this.BoneIndexToAnimationNode.Clear();
    for (var b = 0; b < this.boneCount_; ++b) {
      var anodIndex = this.boneToAnimationTable_[b];
      if (anodIndex != -1) {
        this.BoneIndexToAnimationNode[b] = this.animationNodes_[anodIndex];
      }
    }
  }
}