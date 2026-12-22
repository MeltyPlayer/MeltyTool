using schema.binary;
using schema.binary.attributes;

using sonicadventure.schema.model;

namespace sonicadventure.schema.animation;

[BinarySchema]
public sealed partial class Animation : IBinaryDeserializable {
  [InjectFromContext]
  private SaKeyContext? keyContext_;

  [Ignore]
  private uint Key_ => this.keyContext_?.Key ?? 0;

  public uint ObjectKeyedPointer { get; set; }

  private uint dataOffset_;

  [RAtPointer(nameof(dataOffset_), PointerOriginMember = nameof(Key_))]
  public AnimationData Data { get; private set; }
}

[BinarySchema]
public sealed partial class AnimationData : IBinaryDeserializable {
  private uint frameDataOffset_ { get; set; }
  public uint FrameCount { get; set; }
  public ushort Flags { get; set; }
  public ushort PointerFrameCountPairCount { get; set; }
}