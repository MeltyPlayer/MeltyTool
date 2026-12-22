using fin.schema;
using fin.schema.color;

using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.cmb.mats;

[BinarySchema]
public sealed partial class Material : IBinaryConvertible {
  [InjectFromContext]
  private Version version_ { get; set; }

  [IntegerFormat<byte>]
  public bool isFragmentLightingEnabled;

  [IntegerFormat<byte>]
  public bool isVertexLightingEnabled;

  [IntegerFormat<byte>]
  public bool IsFogEnabled { get; set; }

  [IntegerFormat<byte>]
  public RenderLayer RenderLayer { get; set; }

  [IntegerFormat<byte>]
  public CullMode faceCulling;

  [IntegerFormat<byte>]
  public bool isPolygonOffsetEnabled;

  private short rawPolygonOffset_;

  [Ignore]
  public float polygonOffset => this.rawPolygonOffset_ / 65534f;

  /// <summary>
  ///   Always 0 in all 4,323 LM3D materials (and unused by LM3D at 0x3EA3FC);
  ///   0 in 11,363 Ever Oasis materials and 1 in 15 Ever Oasis materials.
  /// </summary>
  [Unknown]
  [RIf(nameof(version_), IfCompare.Greater, Version.MAJORAS_MASK_3D)]
  public uint? unk0;

  [RIf(nameof(version_), IfCompare.Greater, Version.MAJORAS_MASK_3D)]
  private short? textureMappersUsed16_;

  [RIf(nameof(version_), IfCompare.Greater, Version.MAJORAS_MASK_3D)]
  private short? textureCoordsUsed16_;

  [RIf(nameof(version_), IfCompare.LessOrEqual, Version.MAJORAS_MASK_3D)]
  private uint? textureMappersUsed32_;

  [RIf(nameof(version_), IfCompare.LessOrEqual, Version.MAJORAS_MASK_3D)]
  private uint? textureCoordsUsed32_;

  [Ignore]
  public uint textureMappersUsed => this.version_ > Version.MAJORAS_MASK_3D
      ? (uint) (this.textureMappersUsed16_ ?? 0)
      : (this.textureMappersUsed32_ ?? 0);

  [Ignore]
  public uint textureCoordsUsed => this.version_ > Version.MAJORAS_MASK_3D
      ? (uint) (this.textureCoordsUsed16_ ?? 0)
      : (this.textureCoordsUsed32_ ?? 0);

  [ElementCount(3)]
  public TexMapper[] texMappers { get; private set; }

  [ElementCount(3)]
  public TexCoords[] texCoords { get; private set; }

  public Rgba32 emissionColor { get; private set; } = new();
  public Rgba32 ambientColor { get; private set; } = new();
  public Rgba32 diffuseRgba { get; private set; } = new();
  public Rgba32 specular0Color { get; private set; } = new();
  public Rgba32 specular1Color { get; private set; } = new();

  [ElementCount(6)]
  public Rgba32[] constantColors { get; private set; }

  public readonly float[] bufferColor = new float[4];

  [IntegerFormat<ushort>]
  public BumpTexture bumpTexture;

  [IntegerFormat<ushort>]
  public BumpMode bumpMode;

  [IntegerFormat<uint>]
  public bool isBumpRenormalized;

  public LayerConfig layerConfig;

  [IntegerFormat<ushort>]
  public FresnelConfig fresnelSelector;

  [IntegerFormat<byte>]
  public bool isClampHighlight;

  [IntegerFormat<byte>]
  public bool isDistribution0Enabled;

  [IntegerFormat<byte>]
  public bool isDistribution1Enabled;

  [IntegerFormat<byte>]
  public bool isGeometricFactor0Enabled;

  [IntegerFormat<byte>]
  public bool isGeometricFactor1Enabled;

  [IntegerFormat<byte>]
  public bool isReflectionEnabled;

  public readonly Sampler distibution0Sampler = new();
  public readonly Sampler distibution1Sampler = new();
  public readonly Sampler reflectanceRSampler = new();
  public readonly Sampler reflectanceGSampler = new();
  public readonly Sampler reflectanceBSampler = new();
  public readonly Sampler fresnelSampler = new();

  public uint texEnvStageCount;

  [ElementCount(6)]
  public short[] texEnvStagesIndices = new short[6];

  [IntegerFormat<byte>]
  public bool alphaTestEnabled;

  private byte rawAlphaTestReferenceValue_;

  [Ignore]
  public float alphaTestReferenceValue => this.rawAlphaTestReferenceValue_ / 255f;

  [IntegerFormat<ushort>]
  public TestFunc alphaTestFunction;

  [IntegerFormat<byte>]
  public bool depthTestEnabled;

  [IntegerFormat<byte>]
  public bool depthWriteEnabled;

  [IntegerFormat<ushort>]
  public TestFunc depthTestFunction;

  [IntegerFormat<byte>]
  public BlendMode blendMode;

  [IntegerFormat<byte>]
  public bool LogicOpEnabled { get; set; }

  public ushort LogicOp { get; set; }

  [IntegerFormat<ushort>]
  public BlendFactor colorSrcFunc;

  [IntegerFormat<ushort>]
  public BlendFactor colorDstFunc;

  public BlendEquation colorEquation;

  [IntegerFormat<ushort>]
  public BlendFactor alphaSrcFunc;

  [IntegerFormat<ushort>]
  public BlendFactor alphaDstFunc;

  public BlendEquation alphaEquation;

  public readonly float[] blendColor = new float[4];

  [RIf(nameof(version_), IfCompare.Greater, Version.OCARINA_OF_TIME_3D)]
  [IntegerFormat<byte>]
  private bool? stencilEnabled_;

  [RIf(nameof(version_), IfCompare.Greater, Version.OCARINA_OF_TIME_3D)]
  private byte? stencilReferenceValue_;

  [RIf(nameof(version_), IfCompare.Greater, Version.OCARINA_OF_TIME_3D)]
  private byte? stencilBufferMask_;

  [RIf(nameof(version_), IfCompare.Greater, Version.OCARINA_OF_TIME_3D)]
  private byte? stencilBuffer_;

  [RIf(nameof(version_), IfCompare.Greater, Version.OCARINA_OF_TIME_3D)]
  [IntegerFormat<ushort>]
  private TestFunc? stencilFunc_;

  [RIf(nameof(version_), IfCompare.Greater, Version.OCARINA_OF_TIME_3D)]
  [IntegerFormat<ushort>]
  private StencilTestOp? stencilFailOp_;

  [RIf(nameof(version_), IfCompare.Greater, Version.OCARINA_OF_TIME_3D)]
  [IntegerFormat<ushort>]
  private StencilTestOp? stencilZFailOp_;

  [RIf(nameof(version_), IfCompare.Greater, Version.OCARINA_OF_TIME_3D)]
  [IntegerFormat<ushort>]
  private StencilTestOp? stencilZPassOp_;

  /// <summary>
  ///   Hash of the material name (GrezzoHashUtil.HashName), used by
  ///   GetMaterialIndexByName in versions > OoT3D (verified in LM3D 0x3EA308).
  /// </summary>
  [RIf(nameof(version_), IfCompare.Greater, Version.OCARINA_OF_TIME_3D)]
  private uint? nameHash_;

  [Ignore]
  public bool stencilEnabled => this.stencilEnabled_ ?? false;
  [Ignore]
  public byte stencilReferenceValue => this.stencilReferenceValue_ ?? 0;
  [Ignore]
  public byte stencilBufferMask => this.stencilBufferMask_ ?? 0;
  [Ignore]
  public byte stencilBuffer => this.stencilBuffer_ ?? 0;
  [Ignore]
  public TestFunc stencilFunc => this.stencilFunc_ ?? default;
  [Ignore]
  public StencilTestOp stencilFailOp => this.stencilFailOp_ ?? default;
  [Ignore]
  public StencilTestOp stencilZFailOp => this.stencilZFailOp_ ?? default;
  [Ignore]
  public StencilTestOp stencilZPassOp => this.stencilZPassOp_ ?? default;
  [Ignore]
  public uint nameHash => this.nameHash_ ?? 0;
}