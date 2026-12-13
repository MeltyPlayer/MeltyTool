using fin.data.dictionaries;

using schema.binary;
using schema.binary.attributes;

namespace gdl.schema.anim;

/// <summary>
///   Shamelessly stolen from:
///   https://github.com/haekb/io_scene_gdl/blob/master/src/anim_model.py#L193
/// </summary>
[BinarySchema]
[BasePositionScope]
public sealed partial class SkeletalAnimationHeader
    : IBinaryDeserializable, IChildOf<ATreeHeader> {
  public ATreeHeader Parent { get; set; }

  public uint CompressAngPointer { get; set; }
  public uint CompressPosPointer { get; set; }
  public uint CompressScalePointer { get; set; }

  public uint BlockPointer { get; set; }

  public uint SequencePointer { get; set; }
  private uint sequenceCount_;
  public uint ObjectCount { get; set; }

  [RAtPointerOrNull(nameof(CompressAngPointer))]
  [ElementCount(256)]
  public float[] CompressedAngles { get; set; }

  [RAtPointerOrNull(nameof(CompressPosPointer))]
  [ElementCount(256)]
  public float[] CompressedPositions { get; set; }

  [RAtPointerOrNull(nameof(CompressScalePointer))]
  [ElementCount(256)]
  public float[] CompressedScales { get; set; }

  [Ignore]
  public ListDictionary<ANodeInfo, SkeletalAnimationSequence>
      SkeletalSequencesByBone { get; } = new();

  [RLogic]
  private void ReadSequences_(IBinaryReader br) {
    this.SkeletalSequencesByBone.Clear();
    foreach (var bone in this.Parent.ANodeInfos) {
      if (bone.Type is AnimType.SKEL_ANIM) {
        br.ScopedReadAt(
            bone.SequenceOffset,
            () => {
              for (var i = 0; i < this.sequenceCount_; ++i) {
                var animationSequence = new SkeletalAnimationSequence {
                    Parent = this,
                    Header = this.Parent.ATreeSequences[i],
                };
                animationSequence.Read(br);
                this.SkeletalSequencesByBone.Add(bone, animationSequence);
              }
            });
      }
    }
  }
}