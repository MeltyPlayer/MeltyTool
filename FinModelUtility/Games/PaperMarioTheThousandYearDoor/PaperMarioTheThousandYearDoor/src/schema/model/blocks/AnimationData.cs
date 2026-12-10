using fin.schema.vector;

using schema.binary;
using schema.binary.attributes;

namespace ttyd.schema.model.blocks;

/// <summary>
///   Shamelessly stolen from:
///   https://github.com/PistonMiner/ttyd-tools/blob/master/ttyd-tools/docs/MarioSt_AnimGroupBase.bt#L377
/// </summary>
[BinarySchema]
[PositionScope]
public partial class AnimationData : IBinaryDeserializable {
  private uint DataSize { get; set; }

  private uint BaseInfoCount { get; set; }
  private uint KeyframeCount { get; set; }
  private uint VertexPositionDeltaCount { get; set; }
  private uint VertexNormalDeltaCount { get; set; }
  private uint TextureCoordinateTransformDeltaCount { get; set; }
  private uint VisibilityGroupDeltaCount { get; set; }
  private uint GroupTransformDataDeltaCount { get; set; }
  private uint wAnimDataType8Count { get; set; }

  private uint BaseInfoOffset { get; set; }
  private uint KeyframeOffset { get; set; }
  private uint VertexPositionDeltaOffset { get; set; }
  private uint VertexNormalDeltaOffset { get; set; }
  private uint TextureCoordinateTransformDeltaOffset { get; set; }
  private uint VisibilityGroupDeltaOffset { get; set; }
  private uint GroupTransformDataDeltaOffset { get; set; }
  private uint wAnimDataType8Offset { get; set; }

  [SequenceLength(6)]
  private float[] unk_;

  [RSequenceLength(nameof(BaseInfoCount))]
  [RAtPositionOrNull(nameof(BaseInfoOffset))]
  public AnimationModelFileAnimationBaseInfo[] BaseInfos { get; set; }

  [RSequenceLength(nameof(KeyframeCount))]
  [RAtPositionOrNull(nameof(KeyframeOffset))]
  public AnimationModelFileAnimationKeyframe[] Keyframes { get; set; }

  [RSequenceLength(nameof(VertexPositionDeltaCount))]
  [RAtPositionOrNull(nameof(VertexPositionDeltaOffset))]
  public AnimationModelFileAnimationVectorDelta[] VertexPositionDeltas {
    get;
    set;
  }

  [RSequenceLength(nameof(VertexNormalDeltaCount))]
  [RAtPositionOrNull(nameof(VertexNormalDeltaOffset))]
  public AnimationModelFileAnimationVectorDelta[] VertexNormalDeltas {
    get;
    set;
  }

  [RSequenceLength(nameof(TextureCoordinateTransformDeltaCount))]
  [RAtPositionOrNull(nameof(TextureCoordinateTransformDeltaOffset))]
  public AnimationModelFileAnimationTextureCoordinateTransformDelta[]
      TextureCoordinateTransformDeltas { get; set; }

  [RSequenceLength(nameof(VisibilityGroupDeltaCount))]
  [RAtPositionOrNull(nameof(VisibilityGroupDeltaOffset))]
  public AnimationModelFileAnimationVisibilityGroupStatus[]
      VisibilityGroupDeltas { get; set; }

  [RSequenceLength(nameof(GroupTransformDataDeltaCount))]
  [RAtPositionOrNull(nameof(GroupTransformDataDeltaOffset))]
  public GroupTransformDelta[]
      GroupTransformDataDeltas { get; set; }

}

[BinarySchema]
public sealed partial class
    AnimationModelFileAnimationBaseInfo : IBinaryConvertible {
  [IntegerFormat(SchemaIntegerType.UINT32)]
  public bool Loop { get; set; }

  public float Start { get; set; }
  public float End { get; set; }
}

[BinarySchema]
public sealed partial class AnimationModelFileAnimationKeyframe
    : IBinaryConvertible {
  public float Time { get; set; }

  public uint VertexPositionDeltaBaseIndex { get; set; }
  public uint VertexPositionDeltaCount { get; set; }

  public uint VertexNormalDeltaBaseIndex { get; set; }
  public uint VertexNormalDeltaCount { get; set; }

  public uint TextureCoordinateTransformDeltaBaseIndex { get; set; }
  public uint TextureCoordinateTransformDeltaCount { get; set; }

  public uint VisibilityGroupDeltaBaseIndex { get; set; }
  public uint VisibilityGroupDeltaCount { get; set; }

  public uint GroupTransformDataDeltaBaseIndex { get; set; }
  public uint GroupTransformDataDeltaCount { get; set; }
}

[BinarySchema]
public sealed partial class AnimationModelFileAnimationVectorDelta
    : IBinaryConvertible {
  public byte IndexDelta { get; set; }

  public Vector3b CoordinateDeltas { get; } = new();
}

[BinarySchema]
public sealed partial class
    AnimationModelFileAnimationTextureCoordinateTransformDelta
    : IBinaryConvertible {
  public byte IndexDelta { get; set; }
  public sbyte wFrameExtDelta { get; set; }
  private short padding_;
  public float TranslateXDelta { get; set; }
  public float TranslateYDelta { get; set; }
}

[BinarySchema]
public sealed partial class AnimationModelFileAnimationVisibilityGroupStatus
    : IBinaryConvertible {
  public byte VisibilityGroupId { get; set; }
  public sbyte Visible { get; set; }
}


[BinarySchema]
public sealed partial class GroupTransformDelta
    : IBinaryConvertible {
  public byte IndexDelta { get; set; }
  public sbyte ValueDelta { get; set; }
  public sbyte InTangentDegrees { get; set; }
  public sbyte OutTangentDegrees { get; set; }
}