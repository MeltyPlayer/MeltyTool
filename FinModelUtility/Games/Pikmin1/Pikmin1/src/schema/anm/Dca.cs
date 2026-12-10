using schema.binary;
using schema.binary.attributes;

namespace pikmin1.schema.anm {
  [BinarySchema]
  public sealed partial class Dca : IDcx {
    [WSizeOfMember(nameof(AnimationData))]
    private uint animationLength_;

    [StringLength(SchemaIntegerType.INT32)]
    public string Name { get; set; }
    
    public IDcxAnimationData AnimationData { get; } = new DcaAnimationData();
   
    public override string ToString() => this.Name;
  }


  [BinarySchema]
  public sealed partial class DcaAnimationData : IDcxAnimationData {
    [WLengthOfSequence(nameof(JointDataList))]
    public uint jointCount_ { get; private set; }
    public uint FrameCount { get; set; }

    [SequenceLength(SchemaIntegerType.INT32)]
    public float[] ScaleValues { get; set; }

    [SequenceLength(SchemaIntegerType.INT32)]
    public float[] RotationValues { get; set; }

    [SequenceLength(SchemaIntegerType.INT32)]
    public float[] PositionValues { get; set; }

    [RSequenceLength(nameof(jointCount_))]
    public DcaJointData[] JointDataList { get; set; }

    [Ignore]
    IDcxJointData[] IDcxAnimationData.JointDataList {
      get => this.JointDataList;
      set => this.JointDataList = value as DcaJointData[];
    }
  }

  [BinarySchema]
  public sealed partial class DcaJointData : IDcxJointData {
    public int JointIndex { get; set; }
    public int ParentIndex { get; set; }

    public IDcxAxes ScaleAxes { get; } = new DcaAxes();
    public IDcxAxes RotationAxes { get; } = new DcaAxes();
    public IDcxAxes PositionAxes { get; } = new DcaAxes();
  }

  [BinarySchema]
  public sealed partial class DcaAxes : IDcxAxes {
    public IDcxAxis[] Axes { get; } = [
        new DcaAxis(),
        new DcaAxis(),
        new DcaAxis()
    ];
  }

  [BinarySchema]
  public sealed partial class DcaAxis : IDcxAxis {
    public int FrameCount { get; set; }
    public int FrameOffset { get; set; }

    [Ignore]
    public int Unknown => 0;
  }
}