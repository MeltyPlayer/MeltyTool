using System.Collections.Generic;
using System.Linq;
using System.Numerics;

using fin.math;
using fin.util.enumerables;

using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.cmb.sklm;

[BinarySchema]
public sealed partial class Sepd : IBinaryConvertible {
  [InjectFromContext]
  private Cmb? cmb_ { get; set; }

  [InjectFromContext]
  private Version version_ { get; set; }

  private readonly string magic_ = "sepd";

  public uint chunkSize;

  [WElementCountOf(nameof(primitiveSetOffsets_))]
  [WElementCountOf(nameof(primitiveSets))]
  private ushort primSetCount_;

  /**
    Bit Flags: (HasTangents was added in versions > OoT:3D (aka 6))
       HasPosition : 00000001
       HasNormals  : 00000010
       HasTangents : 00000100 (MM3D/LM3D/EO only)
       HasColors   : 00000100
       HasUV0      : 00001000
       HasUV1      : 00010000
       HasUV2      : 00100000
       HasIndices  : 01000000
       HasWeights  : 10000000
   */
  public ushort vertFlags { get; set; }

  private int FlagIndex_(int baseIndex)
    => this.version_ > Version.OCARINA_OF_TIME_3D && baseIndex >= 2
        ? baseIndex + 1
        : baseIndex;

  [Ignore]
  public bool HasPosition => this.vertFlags.GetBit(0);

  [Ignore]
  public bool HasNormal => this.vertFlags.GetBit(1);

  [Ignore]
  public bool HasTangent
    => this.version_ > Version.OCARINA_OF_TIME_3D && this.vertFlags.GetBit(2);

  [Ignore]
  public bool HasColor => this.vertFlags.GetBit(this.FlagIndex_(2));

  [Ignore]
  public bool HasUv0 => this.vertFlags.GetBit(this.FlagIndex_(3));

  [Ignore]
  public bool HasUv1 => this.vertFlags.GetBit(this.FlagIndex_(4));

  [Ignore]
  public bool HasUv2 => this.vertFlags.GetBit(this.FlagIndex_(5));

  [Ignore]
  public bool HasBoneIndices => this.vertFlags.GetBit(this.FlagIndex_(6));

  [Ignore]
  public bool HasBoneWeights => this.vertFlags.GetBit(this.FlagIndex_(7));

  public IEnumerable<(float X, float Y, float Z)> ReadPositions()
    => DataTypeUtil.Read(this.cmb_!.vatr.position, this.position, 3)
                   .SeparateTriplets();

  public IEnumerable<(float X, float Y, float Z)> ReadNormals()
    => DataTypeUtil.Read(this.cmb_!.vatr.normal, this.normal, 3)
                   .SeparateTriplets();

  public IEnumerable<(byte R, byte G, byte B, byte A)> ReadColors()
    => DataTypeUtil.Read(this.cmb_!.vatr.color, this.color, 4)
                   .Select(v => (byte) (255 * v))
                   .SeparateQuadruplets();

  public IEnumerable<(float X, float Y)> ReadUv0()
    => DataTypeUtil.Read(this.cmb_!.vatr.uv0, this.uv0, 2)
                   .SeparatePairs();

  public IEnumerable<(float X, float Y)> ReadUv1()
    => DataTypeUtil.Read(this.cmb_!.vatr.uv1, this.uv1, 2)
                   .SeparatePairs();

  public IEnumerable<(float X, float Y)> ReadUv2()
    => DataTypeUtil.Read(this.cmb_!.vatr.uv2, this.uv2, 2)
                   .SeparatePairs();

  public IEnumerable<float> ReadBoneIndices()
    => DataTypeUtil.Read(this.cmb_!.vatr.bIndices,
                         this.bIndices,
                         this.boneDimensions);

  public IEnumerable<float> ReadBoneWeights()
    => DataTypeUtil.Read(this.cmb_!.vatr.bWeights,
                         this.bWeights,
                         this.boneDimensions);

  public float[] meshCenter { get; } = new float[3];
  public float[] positionOffset { get; } = new float[3];

  [Ignore]
  private bool hasMinAndMax_ => this.version_.SupportsMinAndMaxInSepd();

  // Min coordinate of the shape
  [RIf(nameof(hasMinAndMax_))]
  [ElementCount(3)]
  public float[]? min { get; private set; }

  // Max coordinate of the shape
  [RIf(nameof(hasMinAndMax_))]
  [ElementCount(3)]
  public float[]? max { get; private set; }

  public readonly VertexAttribute position = new();
  public readonly VertexAttribute normal = new();

  [Ignore]
  private bool hasTangents_ => this.version_.SupportsInSepd();

  [RIf(nameof(hasTangents_))]
  public VertexAttribute? tangents;

  public VertexAttribute color { get; set; } = new();
  public readonly VertexAttribute uv0 = new();
  public readonly VertexAttribute uv1 = new();
  public readonly VertexAttribute uv2 = new();
  public readonly VertexAttribute bIndices = new();
  public readonly VertexAttribute bWeights = new();

  // How many weights each vertex has for this shape
  public ushort boneDimensions;

  /**
    Note: Constant values are set in "VertexAttribute" (Use constants instead of an array to save space, assuming all values are the same)
      #Bit Flags:
      # PositionUseConstant : 00000001
      # NormalsUseConstant  : 00000010
      # TangentsUseConstant : 00000100 (MM3D/LM3D/EO only)
      # ColorsUseConstant   : 00000100
      # UV0UseConstant      : 00001000
      # UV1UseConstant      : 00010000
      # UV2UseConstant      : 00100000
      # IndicesUseConstant  : 01000000
      # WeightsUseConstant  : 10000000
  */
  public ushort constantFlags;

  [RElementCount(nameof(primSetCount_))]
  private short[] primitiveSetOffsets_;

  [AlignStart(4)]
  [RElementCount(nameof(primSetCount_))]
  public PrimitiveSet[] primitiveSets { get; set; }
}