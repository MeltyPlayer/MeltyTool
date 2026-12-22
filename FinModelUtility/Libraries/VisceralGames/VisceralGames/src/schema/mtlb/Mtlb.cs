using System.Numerics;

using fin.schema.vector;

using schema.binary;
using schema.binary.attributes;

namespace visceral.schema.mtlb;

public enum MtlbVersion : uint {
  DEAD_SPACE_1 = 0x10,
  DEAD_SPACE_3 = 0x13,
}

[BinarySchema]
[Endianness(Endianness.LittleEndian)]
public sealed partial class Mtlb : IBinaryDeserializable {
  private readonly uint magic_ = 0x0aa0deed;
  public MtlbVersion Version { get; private set; }
  public uint Id { get; private set; }

  [SwitchOn(nameof(Version))]
  [SwitchCase(MtlbVersion.DEAD_SPACE_1, typeof(Ds1Body_))]
  [SwitchCase(MtlbVersion.DEAD_SPACE_3, typeof(Ds3Body_))]
  private IMtlbBody_ body_ = null!;

  [Ignore]
  public string Name => this.body_.Name;

  [Ignore]
  public IReadOnlyList<MtlbChannel> HighLodMaterialChannels
    => this.body_.HighLodMaterialChannels;

  [Ignore]
  public IReadOnlyList<MtlbChannel> LowLodMaterialChannels
    => this.body_.LowLodMaterialChannels;

  private interface IMtlbBody_ : IBinaryDeserializable {
    string Name { get; }
    IReadOnlyList<MtlbChannel> HighLodMaterialChannels { get; }
    IReadOnlyList<MtlbChannel> LowLodMaterialChannels { get; }
  }

  [BinarySchema]
  [ProvideToContext]
  private sealed partial class Ds1Body_ : IMtlbBody_ {
    private const int HEADER_SIZE_ = 0x0c;

    [SkipToPosition(0x10 - HEADER_SIZE_)]
    private uint stringsLength_;

    [SkipToPosition(0x40 - HEADER_SIZE_)]
    private ushort highLodChannelCount_;
    private ushort lowLodChannelCount_;

    public uint ValuesOffset { get; private set; }
    public uint StringsOffset { get; private set; }

    [RAtPointer(nameof(StringsOffset),
                Base = nameof(stringsLength_))]
    [NullTerminated]
    public string Name { get; private set; } = "";

    [SkipToPosition(0x50 - HEADER_SIZE_)]
    [RElementCount(nameof(highLodChannelCount_))]
    private Ds1Channel_[] highLodChannels_ = [];

    [RElementCount(nameof(lowLodChannelCount_))]
    private Ds1Channel_[] lowLodChannels_ = [];

    [Ignore]
    public IReadOnlyList<MtlbChannel> HighLodMaterialChannels
      => this.highLodChannels_.Select(c => c.ToChannel()).ToArray();

    [Ignore]
    public IReadOnlyList<MtlbChannel> LowLodMaterialChannels
      => this.lowLodChannels_.Select(c => c.ToChannel()).ToArray();
  }

  [BinarySchema]
  private sealed partial class Ds1Channel_ : IBinaryDeserializable {
    [InjectFromContext]
    private Ds1Body_ body_ = null!;

    [Ignore]
    private uint ValuesOffset_ => this.body_.ValuesOffset;

    [Ignore]
    private uint StringsOffset_ => this.body_.StringsOffset;

    private uint id_;
    public MtlbChannelCategory Category { get; private set; }
    private uint typeRelOffset_;
    private uint unk0_;
    private uint unk1_;
    private uint valRelOffset_;
    private uint pathRelOffset_;

    [RAtPointer(nameof(typeRelOffset_),
                Base = nameof(StringsOffset_))]
    [NullTerminated]
    private string typeString_ = "";

    [RAtPointer(nameof(pathRelOffset_),
                Base = nameof(StringsOffset_))]
    [NullTerminated]
    public string Path { get; private set; } = "";

    [Ignore]
    public MtlbChannelType Type => this.typeString_.ToMtlbChannelType();

    [Ignore]
    private bool IsSampler_
      => this.Category == MtlbChannelCategory.Sampler ||
         this.Type.IsSampler();

    [Ignore]
    private bool IsColor_ => !this.IsSampler_;

    [RIf(nameof(IsSampler_))]
    [RAtPointer(nameof(valRelOffset_),
                Base = nameof(ValuesOffset_))]
    public Vector2i? IdValues { get; private set; }

    [RIf(nameof(IsColor_))]
    [RAtPointer(nameof(valRelOffset_),
                Base = nameof(ValuesOffset_))]
    public Vector4? ColorValues { get; private set; }

    public MtlbChannel ToChannel() => new() {
        MtlbChannelCategory = this.Category,
        Type = this.Type,
        ColorValues = this.ColorValues,
        IdValues = this.IdValues,
        TextureId = this.IdValues != null ? (uint) this.IdValues[1] : null,
        Path = this.Path,
    };
  }

  [BinarySchema]
  [ProvideToContext]
  private sealed partial class Ds3Body_ : IMtlbBody_ {
    private const int HEADER_SIZE_ = 0x0c;

    [SkipToPosition(0x56 - HEADER_SIZE_)]
    private ushort channelCount_;

    private ushort tableOffset_;

    [PadStart(2)]
    public ushort ValuesOffset { get; private set; }

    [PadStart(2)]
    public ushort StringsOffset { get; private set; }

    [RAtPointer(nameof(StringsOffset))]
    [NullTerminated]
    public string Name { get; private set; } = "";

    [RAtPointer(nameof(tableOffset_))]
    [RElementCount(nameof(channelCount_))]
    private Ds3Channel_[] channels_ = [];

    [Ignore]
    public IReadOnlyList<MtlbChannel> HighLodMaterialChannels
      => this.channels_.Select(c => c.ToChannel()).ToArray();

    [Ignore]
    public IReadOnlyList<MtlbChannel> LowLodMaterialChannels => [];
  }

  [BinarySchema]
  private sealed partial class Ds3Channel_ : IBinaryDeserializable {
    [InjectFromContext]
    private Ds3Body_ body_ = null!;

    [Ignore]
    private uint ValuesOffset_ => this.body_.ValuesOffset;

    [Ignore]
    private uint StringsOffset_ => this.body_.StringsOffset;

    private uint id_;
    private ushort rawCategory_;
    private ushort valRelOffset_;
    private ushort typeRelOffset_;
    private ushort pathRelOffset_;

    [RAtPointer(nameof(typeRelOffset_),
                Base = nameof(StringsOffset_))]
    [NullTerminated]
    private string typeString_ = "";

    [RAtPointer(nameof(pathRelOffset_),
                Base = nameof(StringsOffset_))]
    [NullTerminated]
    public string Path { get; private set; } = "";

    [Ignore]
    public MtlbChannelCategory Category => (MtlbChannelCategory) this.rawCategory_;

    [Ignore]
    public MtlbChannelType Type => this.typeString_.ToMtlbChannelType();

    [Ignore]
    private bool IsSampler_
      => this.Category == MtlbChannelCategory.Sampler ||
         this.Type.IsSampler();

    [Ignore]
    private bool IsColor0_ => !this.IsSampler_ && this.rawCategory_ == 0;

    [Ignore]
    private bool IsColor1_ => !this.IsSampler_ && this.rawCategory_ == 1;

    [Ignore]
    private bool IsColor2_ => !this.IsSampler_ && this.rawCategory_ == 2;

    [Ignore]
    private bool IsColorOther_
      => !this.IsSampler_ && this.rawCategory_ is not (0 or 1 or 2);

    [RIf(nameof(IsSampler_))]
    [RAtPointer(nameof(valRelOffset_),
                Base = nameof(ValuesOffset_))]
    public uint? TextureId { get; private set; }

    [RIf(nameof(IsColor0_))]
    [RAtPointer(nameof(valRelOffset_),
                Base = nameof(ValuesOffset_))]
    private float? color0_;

    [RIf(nameof(IsColor1_))]
    [RAtPointer(nameof(valRelOffset_),
                Base = nameof(ValuesOffset_))]
    private Vector2? color1_;

    [RIf(nameof(IsColor2_))]
    [RAtPointer(nameof(valRelOffset_),
                Base = nameof(ValuesOffset_))]
    private Vector3? color2_;

    [RIf(nameof(IsColorOther_))]
    [RAtPointer(nameof(valRelOffset_),
                Base = nameof(ValuesOffset_))]
    private Vector4? colorOther_;

    public MtlbChannel ToChannel() => new() {
        MtlbChannelCategory = this.Category,
        Type = this.Type,
        ColorValues = this.IsSampler_
            ? null
            : this.rawCategory_ switch {
                0 => new Vector4(this.color0_!.Value, 0, 0, 0),
                1 => new Vector4(this.color1_!.Value, 0, 0),
                2 => new Vector4(this.color2_!.Value, 0),
                _ => this.colorOther_!.Value,
            },
        IdValues = null,
        TextureId = this.TextureId,
        Path = this.Path,
    };
  }
}

public enum MtlbChannelCategory {
  Sampler = 5,
}

public enum MtlbChannelType {
  NotSupported,
  OcclusionSampler,
  DiffuseSampler,
  NormalSampler,
  EmissiveSampler,
  SpecEnvMapSampler,
  SpecularTexSampler,
  AmbLightAmbOcclIntensityFacingRatio,
  bumpDiffLgtSpecModShinnyness,
  g_blinkParams,
  g_materialNormalMapScale,
  g_skinPSParams,
  Shininess,
}

internal static class MtlbChannelTypeExtensions {
  public static MtlbChannelType ToMtlbChannelType(this string typeText)
    => typeText switch {
        "AmbLightAmbOcclIntensityFacingRatio" => MtlbChannelType
            .AmbLightAmbOcclIntensityFacingRatio,
        "bumpDiffLgtSpecModShinnyness" => MtlbChannelType
            .bumpDiffLgtSpecModShinnyness,
        "colorTexSampler"
            or "colorTex2Sampler"
            or "colorMapSampler"
            or "g_Sampler"
            or "g_colorTexSampler"
            or "g_materialBaseMap"
            or "ColorTexture" => MtlbChannelType.DiffuseSampler,
        "g_blinkParams" => MtlbChannelType.g_blinkParams,
        "g_materialNormalMapScale" => MtlbChannelType
            .g_materialNormalMapScale,
        "g_skinPSParams" => MtlbChannelType.g_skinPSParams,
        "normalSampler"
            or "g_materialNormalMap"
            or "g_normalSampler"
            or "g_NormalMapSampler"
            or "normalMapSampler"
            or "norm_map_sampler"
            or "NormalTexture" => MtlbChannelType.NormalSampler,
        "OcclusionTexSampler"
            or "AoMapSampler"
            or "ambientOcclusionMapSampler" => MtlbChannelType.OcclusionSampler,
        "SelfIllumTexSampler"
            or "g_selfIllumTexSampler"
            or "lightMapSampler"
            or "LightMapSampler" => MtlbChannelType.EmissiveSampler,
        "Shinnyness"
            or "g_SpecularExponent" => MtlbChannelType.Shininess,
        "SpecEnvMapSampler"
            or "g_specSampler"
            or "g_materialSpecMap" => MtlbChannelType.SpecEnvMapSampler,
        "SpecularTexSampler"
            or "g_GlossMapSampler"
            or "specularMapSampler"
            or "glossSampler"
            or "gloss_map_sampler" => MtlbChannelType.SpecularTexSampler,
        _ => MtlbChannelType.NotSupported
    };

  public static bool IsSampler(this MtlbChannelType type)
    => type is MtlbChannelType.DiffuseSampler
               or MtlbChannelType.NormalSampler
               or MtlbChannelType.OcclusionSampler
               or MtlbChannelType.EmissiveSampler
               or MtlbChannelType.SpecEnvMapSampler
               or MtlbChannelType.SpecularTexSampler;
}

public sealed class MtlbChannel {
  public MtlbChannelCategory MtlbChannelCategory { get; set; }
  public MtlbChannelType Type { get; set; }
  public Vector4? ColorValues { get; set; }
  public Vector2i? IdValues { get; set; }
  public uint? TextureId { get; set; }
  public string Path { get; set; }
}