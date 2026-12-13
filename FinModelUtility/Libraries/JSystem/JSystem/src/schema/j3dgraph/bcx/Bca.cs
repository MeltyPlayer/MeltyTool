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
public partial class Bca : IBinaryConvertible, IBcx {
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
  [Magic("J3D1bca1")]
  public sealed partial class BcaHeader : IBinaryConvertible {
    [WSizeOfStream]
    private uint fileSize_;

    private readonly uint sectionCount_ = 1;

    [ElementCount(16)]
    private byte[] padding_ = new byte[16];
  }

  [BinarySchema]
  [Magic(ANF1Section.Signature)]
  [BasePositionScope]
  [ProvideToContext]
  public partial class ANF1Section : IBinaryConvertible, IAnx1 {
    public const string Signature = "ANF1";

    [WSizeOfMember(nameof(Data), IncludedHeaderBytes = 8)]
    private uint sectionSize_;

    [RScopedSize(nameof(sectionSize_), IncludedHeaderBytes = 8)]
    private Anf1Data Data { get; } = new();

    [Ignore]
    public byte LoopFlags => this.Data.LoopFlags;

    [Ignore]
    public byte AngleMultiplier => this.Data.AngleMultiplier;

    [Ignore]
    public ushort AnimLength => this.Data.AnimLength;

    [Ignore]
    public ushort NrJoints => this.Data.NrJoints;

    [Ignore]
    public ushort NrScale => this.Data.NrScale;

    [Ignore]
    public ushort NrRot => this.Data.NrRot;

    [Ignore]
    public ushort NrTrans => this.Data.NrTrans;

    [Ignore]
    public uint JointOffset => this.Data.JointOffset;

    [Ignore]
    public uint ScaleOffset => this.Data.ScaleOffset;

    [Ignore]
    public uint RotOffset => this.Data.RotOffset;

    [Ignore]
    public uint TransOffset => this.Data.TransOffset;

    [Ignore]
    public float[] Scale => this.Data.Scale;

    [Ignore]
    public short[] Rotation => this.Data.Rotation;

    [Ignore]
    public float[] Translation => this.Data.Translation;

    [Ignore]
    public int FrameCount => this.AnimLength;

    [Ignore]
    public IAnimatedJoint[] Joints => this.Data.Joints;

    [BinarySchema]
    private sealed partial class Anf1Data : IBinaryConvertible {
      public byte LoopFlags;
      public byte AngleMultiplier;
      public ushort AnimLength;

      [WElementCountOf(nameof(joints_))]
      public ushort NrJoints { get; private set; }

      [WElementCountOf(nameof(Scale))]
      public ushort NrScale { get; private set; }

      [WElementCountOf(nameof(Rotation))]
      public ushort NrRot { get; private set; }

      [WElementCountOf(nameof(Translation))]
      public ushort NrTrans { get; private set; }

      [WPointerTo(nameof(joints_))]
      public uint JointOffset;

      [WPointerTo(nameof(Scale))]
      public uint ScaleOffset;

      [WPointerTo(nameof(Rotation))]
      public uint RotOffset;

      [WPointerTo(nameof(Translation))]
      public uint TransOffset;

      [RAtPointer(nameof(ScaleOffset))]
      [RElementCount(nameof(NrScale))]
      public float[] Scale;

      [RAtPointer(nameof(RotOffset))]
      [RElementCount(nameof(NrRot))]
      public short[] Rotation;

      [RAtPointer(nameof(TransOffset))]
      [RElementCount(nameof(NrTrans))]
      public float[] Translation;

      [RAtPointer(nameof(JointOffset))]
      [RElementCount(nameof(NrJoints))]
      private AnimatedJoint[] joints_;

      [Ignore]
      public IAnimatedJoint[] Joints => this.joints_;
    }

    [BinarySchema]
    public partial class AnimatedJoint : IBinaryConvertible, IAnimatedJoint {
      [InjectFromContext]
      private ANF1Section parent_ { get; set; }

      [ElementCount(3)]
      public AnimComponent[] axes { get; private set; }

      [Ignore]
      private IJointAnim? values_;

      [Ignore]
      public IJointAnim Values => this.values_ ??= this.BuildValues_();

      private IJointAnim BuildValues_() {
        float rotScale = (float) (1 * Math.PI / 32768f);
        return new JointAnim(
            this,
            this.parent_.Scale,
            this.parent_.Rotation,
            this.parent_.Translation,
            rotScale);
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