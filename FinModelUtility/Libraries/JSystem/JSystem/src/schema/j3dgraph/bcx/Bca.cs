// Decompiled with JetBrains decompiler
// Type: MKDS_Course_Modifier.GCN.BCA
// Assembly: MKDS Course Modifier, Version=4.0.0.0, Culture=neutral, PublicKeyToken=null
// MVID: DAEF8B62-698B-42D0-BEDD-3770EB8C9FE8
// Assembly location: R:\Documents\CSharpWorkspace\Pikmin2Utility\MKDS Course Modifier\MKDS Course Modifier.exe

using System;
using System.IO;
using System.Linq;

using jsystem.G3D_Binary_File_Format;

using schema.binary;
using schema.binary.attributes;


namespace jsystem.schema.j3dgraph.bcx;

/// <summary>
///   BCA files define joint animations where each frame is defined.
/// </summary>
[BinarySchema]
[Endianness(Endianness.BigEndian)]
public partial class Bca : IBinaryDeserializable, IBcx {
  public BcaHeader Header { get; } = new();
  public ANF1Section ANF1 { get; } = new();

  public Bca() { }

  public Bca(byte[] file) {
    using var br = new SchemaBinaryReader((Stream) new MemoryStream(file),
                                          Endianness.BigEndian);
    this.Read(br);
  }

  [Ignore]
  public IAnx1 Anx1 => this.ANF1;

  [BinarySchema]
  public sealed partial class BcaHeader : IBinaryConvertible {
    private readonly string magic_ = "J3D1bca1";

    [WSizeOfStream]
    private uint fileSize_;

    private readonly uint sectionCount_ = 1;

    [SequenceLength(16)]
    private byte[] padding_;
  }

  [BinarySchema]
  [PositionScope]
  public partial class ANF1Section : IBinaryDeserializable, IAnx1 {
    public const string Signature = "ANF1";
    private readonly string magic_ = Signature;
    private uint sectionSize_;

    public byte LoopFlags;
    public byte AngleMultiplier;
    public ushort AnimLength;
    public ushort NrJoints { get; private set; }
    public ushort NrScale { get; private set; }
    public ushort NrRot { get; private set; }
    public ushort NrTrans { get; private set; }
    public uint JointOffset;
    public uint ScaleOffset;
    public uint RotOffset;
    public uint TransOffset;

    [RAtPosition(nameof(ScaleOffset))]
    [RSequenceLength(nameof(NrScale))]
    public float[] Scale;

    [RAtPosition(nameof(RotOffset))]
    [RSequenceLength(nameof(NrRot))]
    public short[] Rotation;

    [RAtPosition(nameof(TransOffset))]
    [RSequenceLength(nameof(NrTrans))]
    public float[] Translation;

    [RAtPosition(nameof(JointOffset))]
    [RSequenceLength(nameof(NrJoints))]
    private AnimatedJoint[] joints_;

    [Ignore]
    public int FrameCount => this.AnimLength;

    [Ignore]
    public IAnimatedJoint[] Joints => this.joints_;

    [ReadLogic]
    private void SetJointValues_(IBinaryReader _) {
      float rotScale = (float) (1 * Math.PI / 32768f);
      foreach (var joint in this.joints_) {
        joint.SetValues(this.Scale,
                        this.Rotation,
                        this.Translation,
                        rotScale);
      }
    }

    [BinarySchema]
    public partial class AnimatedJoint : IBinaryDeserializable, IAnimatedJoint {
      [SequenceLength(3)]
      public AnimComponent[] axes { get; private set; }

      [Ignore]
      public IJointAnim Values { get; private set; }

      public void SetValues(
          float[] scales,
          short[] rotations,
          float[] translations,
          float totScale) {
        this.Values =
            new JointAnim(
                this,
                scales,
                rotations,
                translations,
                totScale);
      }

      public float GetAnimValue(IJointAnimKey[] keys, float t) {
        if (keys.Length == 0)
          return 0.0f;
        return keys.Length == 1 ? keys[0].Value : keys[(int) t].Value;
      }

      [BinarySchema]
      public sealed partial class AnimComponent : IBinaryConvertible {
        public AnimIndex S { get; } = new();
        public AnimIndex R { get; } = new();
        public AnimIndex T { get; } = new();

        [BinarySchema]
        public sealed partial class AnimIndex : IBinaryConvertible {
          public ushort Count;
          public ushort Index;
        }
      }

      public sealed class JointAnim : IJointAnim {
        public JointAnim(
            AnimatedJoint joint,
            float[] scales,
            short[] rotations,
            float[] translations,
            float rotScale) {
          this.Scales = joint.axes.Select(
                                 axisSrc => {
                                   this.SetKeysSt_(
                                       out var axis,
                                       scales,
                                       axisSrc.S);
                                   return axis;
                                 })
                             .ToArray();
          this.Rotations = joint.axes.Select(
                                    axisSrc => {
                                      this.SetKeysR_(out var axis,
                                        rotations,
                                        rotScale,
                                        axisSrc.R);
                                      return axis;
                                    })
                                .ToArray();
          this.Translations = joint.axes.Select(
                                       axisSrc => {
                                         this.SetKeysSt_(out var axis,
                                           translations,
                                           axisSrc.T);
                                         return axis;
                                       })
                                   .ToArray();
        }

        public IJointAnimKey[][] Scales { get; }
        public IJointAnimKey[][] Rotations { get; }
        public IJointAnimKey[][] Translations { get; }

        private void SetKeysSt_(
            out IJointAnimKey[] dst,
            float[] src,
            AnimComponent.AnimIndex component) {
          dst = new IJointAnimKey[component.Count];
          if (component.Count <= 0)
            throw new Exception("Count <= 0");
          if (component.Count == 1) {
            dst[0] = new Key(0, src[component.Index]);
          } else {
            for (var index = 0; index < component.Count; ++index)
              dst[index] =
                  new Key(index, src[component.Index + index]);
          }
        }

        private void SetKeysR_(
            out IJointAnimKey[] dst,
            short[] src,
            float rotScale,
            AnimComponent.AnimIndex component) {
          dst = new IJointAnimKey[component.Count];
          if (component.Count <= 0)
            throw new Exception("Count <= 0");
          if (component.Count == 1) {
            dst[0] =
                new Key(0, src[component.Index] * rotScale);
          } else {
            for (var index = 0; index < component.Count; ++index)
              dst[index] =
                  new Key(index,
                          src[component.Index + index] *
                          rotScale);
          }
        }

        private sealed class Key(int frame, float value) : IJointAnimKey {
          public int Frame { get; } = frame;
          public float Value { get; } = value;
        }
      }
    }
  }
}