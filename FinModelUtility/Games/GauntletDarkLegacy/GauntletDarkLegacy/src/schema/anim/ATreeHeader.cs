using schema.binary;
using schema.binary.attributes;

namespace gdl.schema.anim;

/// <summary>
///   Shamelessly stolen from:
///   https://github.com/haekb/io_scene_gdl/blob/master/src/anim_model.py#L79
/// </summary>
[BinarySchema]
[BasePositionScope]
public sealed partial class ATreeHeader : IBinaryDeserializable {
  private uint aTreeSequencesPointer_;
  private uint skeletalAnimationHeaderPointer_;
  private uint objectAnimationHeaderPointer_;
  private uint aNodeInfoPointer_;
  private uint aNodeCount_;
  private uint aTreeSequenceCount_;

  [CharCount(32)]
  public string Name { get; set; }

  [RAtPointer(nameof(aNodeInfoPointer_))]
  [RElementCount(nameof(aNodeCount_))]
  public ANodeInfo[] ANodeInfos { get; set; }

  [RAtPointer(nameof(aTreeSequencesPointer_))]
  [RElementCount(nameof(aTreeSequenceCount_))]
  public ATreeSequence[] ATreeSequences { get; set; }

  [RAtPointer(nameof(skeletalAnimationHeaderPointer_))]
  public SkeletalAnimationHeader SkeletalAnimationHeader { get; } = new();

  [RAtPointer(nameof(objectAnimationHeaderPointer_))]
  public ObjectAnimationHeader ObjectAnimationHeader { get; } = new();
}