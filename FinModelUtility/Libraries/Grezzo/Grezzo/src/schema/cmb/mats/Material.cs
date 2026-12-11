using fin.schema;
using fin.schema.color;

using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.cmb.mats;

[BinarySchema]
public sealed partial class Material : IBinaryDeserializable {
  [InjectIntoContext]
  private Version version_ { get; set; }

  [IntegerFormat(SchemaIntegerType.Byte)]
  public bool isFragmentLightingEnabled;

  [IntegerFormat(SchemaIntegerType.Byte)]
  public bool isVertexLightingEnabled;

  [IntegerFormat(SchemaIntegerType.Byte)]
  public bool IsFogEnabled { get; set; }

  [IntegerFormat(SchemaIntegerType.Byte)]
  public RenderLayer RenderLayer { get; set; }

  [IntegerFormat(SchemaIntegerType.Byte)]
  public CullMode faceCulling;

  [IntegerFormat(SchemaIntegerType.Byte)]
  public bool isPolygonOffsetEnabled;

  private short rawPolygonOffset_;

  [Ignore]
  public float polygonOffset => this.rawPolygonOffset_ / 65534f;

  [Ignore]
  private bool IsPastMm3d_ => this.version_ > Version.MAJORAS_MASK_3D;

  [Ignore]
  private bool IsMm3dOrEarlier_ => !this.IsPastMm3d_;

  [Unknown]
  [RIf(nameof(IsPastMm3d_))]
  public uint? unk0;

  [RIf(nameof(IsPastMm3d_))]
  private short? textureMappersUsed16_;

  [RIf(nameof(IsPastMm3d_))]
  private short? textureCoordsUsed16_;

  [RIf(nameof(IsMm3dOrEarlier_))]
  private uint? textureMappersUsed32_;

  [RIf(nameof(IsMm3dOrEarlier_))]
  private uint? textureCoordsUsed32_;

  [Ignore]
  public uint textureMappersUsed => this.IsPastMm3d_
      ? (uint) (this.textureMappersUsed16_ ?? 0)
      : (this.textureMappersUsed32_ ?? 0);

  [Ignore]
  public uint textureCoordsUsed => this.IsPastMm3d_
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

  [IntegerFormat(SchemaIntegerType.UInt16)]
  public BumpTexture bumpTexture;

  [IntegerFormat(SchemaIntegerType.UInt16)]
  public BumpMode bumpMode;

  [IntegerFormat(SchemaIntegerType.UInt32)]
  public bool isBumpRenormalized;

  public LayerConfig layerConfig;

  [IntegerFormat(SchemaIntegerType.UInt16)]
  public FresnelConfig fresnelSelector;

  [IntegerFormat(SchemaIntegerType.Byte)]
  public bool isClampHighlight;

  [IntegerFormat(SchemaIntegerType.Byte)]
  public bool isDistribution0Enabled;

  [IntegerFormat(SchemaIntegerType.Byte)]
  public bool isDistribution1Enabled;

  [IntegerFormat(SchemaIntegerType.Byte)]
  public bool isGeometricFactor0Enabled;

  [IntegerFormat(SchemaIntegerType.Byte)]
  public bool isGeometricFactor1Enabled;

  [IntegerFormat(SchemaIntegerType.Byte)]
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

  [IntegerFormat(SchemaIntegerType.Byte)]
  public bool alphaTestEnabled;

  private byte rawAlphaTestReferenceValue_;

  [Ignore]
  public float alphaTestReferenceValue => this.rawAlphaTestReferenceValue_ / 255f;

  [IntegerFormat(SchemaIntegerType.UInt16)]
  public TestFunc alphaTestFunction;

  [IntegerFormat(SchemaIntegerType.Byte)]
  public bool depthTestEnabled;

  [IntegerFormat(SchemaIntegerType.Byte)]
  public bool depthWriteEnabled;

  [IntegerFormat(SchemaIntegerType.UInt16)]
  public TestFunc depthTestFunction;

  [IntegerFormat(SchemaIntegerType.Byte)]
  public BlendMode blendMode;

  [IntegerFormat(SchemaIntegerType.Byte)]
  public bool LogicOpEnabled { get; set; }

  public ushort LogicOp { get; set; }

  [IntegerFormat(SchemaIntegerType.UInt16)]
  public BlendFactor colorSrcFunc;

  [IntegerFormat(SchemaIntegerType.UInt16)]
  public BlendFactor colorDstFunc;

  public BlendEquation colorEquation;

  [IntegerFormat(SchemaIntegerType.UInt16)]
  public BlendFactor alphaSrcFunc;

  [IntegerFormat(SchemaIntegerType.UInt16)]
  public BlendFactor alphaDstFunc;

  public BlendEquation alphaEquation;

  public readonly float[] blendColor = new float[4];

  [Ignore]
  private bool SupportsStencilBuffer_
    => this.version_.SupportsStencilBuffer();

  [RIf(nameof(SupportsStencilBuffer_))]
  [IntegerFormat(SchemaIntegerType.Byte)]
  private bool? stencilEnabled_;

  [RIf(nameof(SupportsStencilBuffer_))]
  private byte? stencilReferenceValue_;

  [RIf(nameof(SupportsStencilBuffer_))]
  private byte? stencilBufferMask_;

  [RIf(nameof(SupportsStencilBuffer_))]
  private byte? stencilBuffer_;

  [RIf(nameof(SupportsStencilBuffer_))]
  [IntegerFormat(SchemaIntegerType.UInt16)]
  private TestFunc? stencilFunc_;

  [RIf(nameof(SupportsStencilBuffer_))]
  [IntegerFormat(SchemaIntegerType.UInt16)]
  private StencilTestOp? stencilFailOp_;

  [RIf(nameof(SupportsStencilBuffer_))]
  [IntegerFormat(SchemaIntegerType.UInt16)]
  private StencilTestOp? stencilZFailOp_;

  [RIf(nameof(SupportsStencilBuffer_))]
  [IntegerFormat(SchemaIntegerType.UInt16)]
  private StencilTestOp? stencilZPassOp_;

  [RIf(nameof(SupportsStencilBuffer_))]
  private uint? stenilUnk1_; // CRC32 of something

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
  [Unknown]
  [Ignore]
  public uint stenilUnk1 => this.stenilUnk1_ ?? 0;
}