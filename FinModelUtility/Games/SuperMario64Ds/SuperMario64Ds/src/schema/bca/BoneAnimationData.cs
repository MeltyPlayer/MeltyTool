using schema.binary;
using schema.binary.attributes;

namespace sm64ds.schema.bca;

/// <summary>
///   Shamelessly stolen from:
///   https://kuribo64.net/get.php?id=KNIJfjt4ZG2tcgDM
///   https://github.com/Arisotura/SM64DSe/blob/master/SM64DSFormats/BCA.cs
/// </summary>
[BinarySchema]
public sealed partial class BoneAnimationData : IBinaryDeserializable, IChildOf<Bca> {
  public Bca Parent { get; set; }

  public AnimationDescriptor ScaleX { get; } = new();
  public AnimationDescriptor ScaleY { get; } = new();
  public AnimationDescriptor ScaleZ { get; } = new();

  public AnimationDescriptor RotationX { get; } = new();
  public AnimationDescriptor RotationY { get; } = new();
  public AnimationDescriptor RotationZ { get; } = new();

  public AnimationDescriptor TranslationX { get; } = new();
  public AnimationDescriptor TranslationY { get; } = new();
  public AnimationDescriptor TranslationZ { get; } = new();

  [Ignore]
  private uint ScaleBase_ => this.Parent.ScaleValuesOffset;

  [Ignore]
  private uint RotationBase_ => this.Parent.RotationValuesOffset;

  [Ignore]
  private uint TranslationBase_ => this.Parent.TranslationValuesOffset;

  [Ignore]
  private ushort ScaleXIndex_ => this.ScaleX.FirstIndex;

  [Ignore]
  private int ScaleXCount_ => this.GetLengthOfChannel_(this.ScaleX);

  [RAtPointer(nameof(ScaleXIndex_), Base = nameof(ScaleBase_), BytesPerUnit = 4)]
  [RElementCount(nameof(ScaleXCount_))]
  [FixedPoint(1, 19, 12)]
  private float[] scaleXRaw_ = [];

  [Ignore]
  private ushort ScaleYIndex_ => this.ScaleY.FirstIndex;

  [Ignore]
  private int ScaleYCount_ => this.GetLengthOfChannel_(this.ScaleY);

  [RAtPointer(nameof(ScaleYIndex_), Base = nameof(ScaleBase_), BytesPerUnit = 4)]
  [RElementCount(nameof(ScaleYCount_))]
  [FixedPoint(1, 19, 12)]
  private float[] scaleYRaw_ = [];

  [Ignore]
  private ushort ScaleZIndex_ => this.ScaleZ.FirstIndex;

  [Ignore]
  private int ScaleZCount_ => this.GetLengthOfChannel_(this.ScaleZ);

  [RAtPointer(nameof(ScaleZIndex_), Base = nameof(ScaleBase_), BytesPerUnit = 4)]
  [RElementCount(nameof(ScaleZCount_))]
  [FixedPoint(1, 19, 12)]
  private float[] scaleZRaw_ = [];

  [Ignore]
  private ushort RotationXIndex_ => this.RotationX.FirstIndex;

  [Ignore]
  private int RotationXCount_ => this.GetLengthOfChannel_(this.RotationX);

  [RAtPointer(nameof(RotationXIndex_), Base = nameof(RotationBase_), BytesPerUnit = 2)]
  [RElementCount(nameof(RotationXCount_))]
  private short[] rotationXRaw_ = [];

  [Ignore]
  private ushort RotationYIndex_ => this.RotationY.FirstIndex;

  [Ignore]
  private int RotationYCount_ => this.GetLengthOfChannel_(this.RotationY);

  [RAtPointer(nameof(RotationYIndex_), Base = nameof(RotationBase_), BytesPerUnit = 2)]
  [RElementCount(nameof(RotationYCount_))]
  private short[] rotationYRaw_ = [];

  [Ignore]
  private ushort RotationZIndex_ => this.RotationZ.FirstIndex;

  [Ignore]
  private int RotationZCount_ => this.GetLengthOfChannel_(this.RotationZ);

  [RAtPointer(nameof(RotationZIndex_), Base = nameof(RotationBase_), BytesPerUnit = 2)]
  [RElementCount(nameof(RotationZCount_))]
  private short[] rotationZRaw_ = [];

  [Ignore]
  private ushort TranslationXIndex_ => this.TranslationX.FirstIndex;

  [Ignore]
  private int TranslationXCount_ => this.GetLengthOfChannel_(this.TranslationX);

  [RAtPointer(nameof(TranslationXIndex_), Base = nameof(TranslationBase_), BytesPerUnit = 4)]
  [RElementCount(nameof(TranslationXCount_))]
  [FixedPoint(1, 19, 12)]
  private float[] translationXRaw_ = [];

  [Ignore]
  private ushort TranslationYIndex_ => this.TranslationY.FirstIndex;

  [Ignore]
  private int TranslationYCount_ => this.GetLengthOfChannel_(this.TranslationY);

  [RAtPointer(nameof(TranslationYIndex_), Base = nameof(TranslationBase_), BytesPerUnit = 4)]
  [RElementCount(nameof(TranslationYCount_))]
  [FixedPoint(1, 19, 12)]
  private float[] translationYRaw_ = [];

  [Ignore]
  private ushort TranslationZIndex_ => this.TranslationZ.FirstIndex;

  [Ignore]
  private int TranslationZCount_ => this.GetLengthOfChannel_(this.TranslationZ);

  [RAtPointer(nameof(TranslationZIndex_), Base = nameof(TranslationBase_), BytesPerUnit = 4)]
  [RElementCount(nameof(TranslationZCount_))]
  [FixedPoint(1, 19, 12)]
  private float[] translationZRaw_ = [];

  [Ignore]
  public (int, float)[] ScaleXValues
    => this.PairFloats_(this.ScaleX, this.scaleXRaw_);

  [Ignore]
  public (int, float)[] ScaleYValues
    => this.PairFloats_(this.ScaleY, this.scaleYRaw_);

  [Ignore]
  public (int, float)[] ScaleZValues
    => this.PairFloats_(this.ScaleZ, this.scaleZRaw_);

  [Ignore]
  public (int, float)[] RotationXValues
    => this.PairRotations_(this.RotationX, this.rotationXRaw_);

  [Ignore]
  public (int, float)[] RotationYValues
    => this.PairRotations_(this.RotationY, this.rotationYRaw_);

  [Ignore]
  public (int, float)[] RotationZValues
    => this.PairRotations_(this.RotationZ, this.rotationZRaw_);

  [Ignore]
  public (int, float)[] TranslationXValues
    => this.PairFloats_(this.TranslationX, this.translationXRaw_);

  [Ignore]
  public (int, float)[] TranslationYValues
    => this.PairFloats_(this.TranslationY, this.translationYRaw_);

  [Ignore]
  public (int, float)[] TranslationZValues
    => this.PairFloats_(this.TranslationZ, this.translationZRaw_);

  private (int, float)[] PairFloats_(AnimationDescriptor descriptor, float[] raw) {
    var increment = this.GetIncrement_(descriptor);
    var values = new (int, float)[raw.Length];
    for (var i = 0; i < raw.Length; i++) {
      values[i] = (i * increment, raw[i]);
    }
    return values;
  }

  private (int, float)[] PairRotations_(AnimationDescriptor descriptor, short[] raw) {
    var increment = this.GetIncrement_(descriptor);
    var values = new (int, float)[raw.Length];
    for (var i = 0; i < raw.Length; i++) {
      values[i] = (i * increment, raw[i] * MathF.PI / 2048.0f);
    }
    return values;
  }

  private int GetLengthOfChannel_(AnimationDescriptor descriptor) {
    if (!descriptor.IncrementOffsetsEachFrame) {
      return 1;
    }

    if (descriptor.InterpolateOddFrames) {
      return this.Parent.NumFrames >> 1 + 1;
    }

    return this.Parent.NumFrames;
  }

  private int GetIncrement_(AnimationDescriptor descriptor) {
    if (!descriptor.IncrementOffsetsEachFrame) {
      return 0;
    }

    return descriptor.InterpolateOddFrames ? 2 : 1;
  }
}