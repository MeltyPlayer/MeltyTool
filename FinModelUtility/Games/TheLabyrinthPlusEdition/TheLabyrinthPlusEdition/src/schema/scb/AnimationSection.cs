using fin.schema;

using schema.binary;
using schema.binary.attributes;

namespace tlpe.scb;

public enum AnimationChannelType : uint {
  TRANSLATION_X = 0,
  TRANSLATION_Y = 1,
  TRANSLATION_Z = 2,
  ROTATION_X = 3,
  ROTATION_Y = 4,
  ROTATION_Z = 5,
  SCALE_X = 6,
  SCALE_Y = 7,
  SCALE_Z = 8,
}

public enum AnimationInterpType : uint {
  LINEAR = 0,
  CONSTANT = 1,
  HERMITE = 2,
}

public enum AnimationExtrapType : uint {
  CONSTANT_0 = 0,
  CYCLE = 1,
  CONSTANT_2 = 2,
  CONSTANT_3 = 3,
}

[BinarySchema]
public sealed partial class AnimationSection : ISection {
  [Unknown]
  private uint unk0_;

  public AnimationChannelType ChannelType { get; set; }

  public AnimationInterpType InterpType { get; set; }

  public AnimationExtrapType ExtrapPre { get; set; }

  public AnimationExtrapType ExtrapPost { get; set; }

  [SequenceLengthSource(SchemaIntegerType.UINT32)]
  public ScbKeyframe[] Keyframes { get; set; }
}

[BinarySchema]
public sealed partial class ScbKeyframe : IBinaryConvertible {
  public int TimeMs { get; set; }
  public float Value { get; set; }
  public float InTangent { get; set; }
  public float OutTangent { get; set; }
}