// Decompiled with JetBrains decompiler
// Type: MKDS_Course_Modifier.GCN.BCK
// Assembly: MKDS Course Modifier, Version=4.0.0.0, Culture=neutral, PublicKeyToken=null
// MVID: DAEF8B62-698B-42D0-BEDD-3770EB8C9FE8
// Assembly location: R:\Documents\CSharpWorkspace\Pikmin2Utility\MKDS Course Modifier\MKDS Course Modifier.exe

using System;
using System.IO;
using System.Linq;

using fin.util.asserts;

using jsystem.G3D_Binary_File_Format;

using schema.binary;
using schema.binary.attributes;


namespace jsystem.schema.j3dgraph.bcx;

/// <summary>
///   BCK files define joint animations with sparse keyframes.
///
///   https://wiki.cloudmodding.com/tww/BCK
/// </summary>
[BinarySchema]
[Endianness(Endianness.BigEndian)]
public partial class Bck : IBinaryDeserializable, IBcx {
  public BckHeader Header { get; } = new();
  public ANK1Section ANK1 { get; } = new();

  public Bck() { }

  public Bck(byte[] file) {
    using var br =
        new SchemaBinaryReader((Stream) new MemoryStream(file),
                               Endianness.BigEndian);
    this.Read(br);
  }

  [Ignore]
  public IAnx1 Anx1 => this.ANK1;

  [BinarySchema]
  public sealed partial class BckHeader : IBinaryConvertible {
    private readonly string magic_ = "J3D1bck1";

    [WSizeOfStream]
    private uint fileSize_;

    private readonly uint sectionCount_ = 1;

    [SequenceLength(16)]
    private byte[] padding_;
  }

  public enum LoopMode : byte {
    ONCE = 0,
    ONCE_AND_RESET = 1,
    LOOP = 2,
    MIRRORED_ONCE = 3,
    MIRRORED_LOOP = 4,
  }

  [BinarySchema]
  [PositionScope]
  public partial class ANK1Section : IBinaryDeserializable, IAnx1 {
    public const string Signature = "ANK1";
    private readonly string magic_ = Signature;
    private uint sectionSize_;

    public LoopMode LoopMode;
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
      var rotScale = MathF.Pow(2, this.AngleMultiplier - 15) * MathF.PI;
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
          float[] Scales,
          short[] Rotations,
          float[] Translations,
          float RotScale) {
        this.Values =
            new JointAnim(
                this,
                Scales,
                Rotations,
                Translations,
                RotScale);
      }

      [BinarySchema]
      public sealed partial class AnimComponent : IBinaryConvertible {
        public AnimIndex S { get; } = new();
        public AnimIndex R { get; } = new();
        public AnimIndex T { get; } = new();
      }

      [BinarySchema]
      public sealed partial class AnimIndex : IBinaryConvertible {
        public ushort Count;
        public ushort Index;
        public ushort TangentMode;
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
            AnimIndex component) {
          dst = new IJointAnimKey[component.Count];
          if (component.Count <= 0)
            throw new Exception("Count <= 0");
          if (component.Count == 1) {
            dst[0] =
                new Key(
                    0,
                    src[component.Index],
                    0,
                    0);
          } else {
            var tangentMode = component.TangentMode;
            var hasTwoTangents = tangentMode == 1;
            Asserts.True(tangentMode == 0 || tangentMode == 1);

            var stride = hasTwoTangents ? 4 : 3;
            for (var index = 0; index < component.Count; ++index) {
              var i = component.Index + stride * index;

              var time = (int) src[i + 0];
              var value = src[i + 1];

              float incomingTangent, outgoingTangent;
              if (hasTwoTangents) {
                incomingTangent = src[i + 2];
                outgoingTangent = src[i + 3];
              } else {
                incomingTangent = outgoingTangent = src[i + 2];
              }

              dst[index] =
                  new Key(
                      time,
                      value,
                      incomingTangent,
                      outgoingTangent);
            }
          }
        }

        private void SetKeysR_(
            out IJointAnimKey[] dst,
            short[] src,
            float rotScale,
            AnimIndex component) {
          dst =
              new IJointAnimKey[component.Count];
          if (component.Count <= 0)
            throw new Exception("Count <= 0");
          if (component.Count == 1) {
            dst[0] = new Key(
                0,
                src[component.Index] * rotScale,
                0,
                0);
          } else {
            var tangentMode = component.TangentMode;
            var hasTwoTangents = tangentMode == 1;
            Asserts.True(tangentMode == 0 || tangentMode == 1);

            var stride = hasTwoTangents ? 4 : 3;
            for (var index = 0; index < component.Count; ++index) {
              var i = component.Index + stride * index;

              var time = src[i + 0];
              var value = src[i + 1] * rotScale;

              float incomingTangent, outgoingTangent;
              if (hasTwoTangents) {
                incomingTangent = src[i + 2] * rotScale;
                outgoingTangent = src[i + 3] * rotScale;
              } else {
                incomingTangent = outgoingTangent = src[i + 2] * rotScale;
              }

              dst[index] =
                  new Key(
                      time,
                      value,
                      incomingTangent,
                      outgoingTangent);
            }
          }
        }

        public sealed class Key(
            int frame,
            float value,
            float incomingTangent,
            float outgoingTangent)
            : IJointAnimKey {
          public int Frame { get; } = frame;
          public float Value { get; } = value;
          public float IncomingTangent { get; } = incomingTangent;
          public float OutgoingTangent { get; } = outgoingTangent;
        }
      }
    }
  }
}