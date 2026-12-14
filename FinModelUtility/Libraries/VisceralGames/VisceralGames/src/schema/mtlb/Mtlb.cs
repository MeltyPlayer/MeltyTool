using System.Numerics;

using fin.schema.vector;
using fin.util.asserts;

using schema.binary;

namespace visceral.schema.mtlb;

public enum MtlbVersion : uint {
  DEAD_SPACE_1 = 0x10,
  DEAD_SPACE_3 = 0x13,
}

public sealed class Mtlb : IBinaryDeserializable {
  public MtlbVersion Version { get; private set; }
  public uint Id { get; private set; }
  public string Name { get; private set; }

  public IReadOnlyList<MtlbChannel> HighLodMaterialChannels {
    get;
    private set;
  }

  public IReadOnlyList<MtlbChannel> LowLodMaterialChannels {
    get;
    private set;
  }

  public void Read(IBinaryReader br) {
    br.AssertUInt32(0x0aa0deed);
    this.Version = (MtlbVersion) br.ReadUInt32();
    Asserts.True(this.Version is MtlbVersion.DEAD_SPACE_1
                                 or MtlbVersion.DEAD_SPACE_3,
                 $"Unsupported MTLB version: 0x{(uint) this.Version:X}");
    this.Id = br.ReadUInt32();

    if (this.Version == MtlbVersion.DEAD_SPACE_1) {
      this.ReadDeadSpace1_(br);
    } else {
      this.ReadDeadSpace3_(br);
    }
  }

  private void ReadDeadSpace1_(IBinaryReader br) {
    br.Position = 0x10;
    var stringsLength = br.ReadUInt32();

    br.Position = 0x40;

    // TODO: These might be wrong
    var highLodChannelCount = br.ReadUInt16();
    var lowLodChannelCount = br.ReadUInt16();

    var valuesOffset = br.ReadUInt32();
    var stringsOffset = br.ReadUInt32();

    this.Name = br.ScopedReadNullTerminatedStringAt(
        stringsOffset + stringsLength);

    br.Position = 0x50;

    var highLodMaterialChannels = new MtlbChannel[highLodChannelCount];
    this.HighLodMaterialChannels = highLodMaterialChannels;
    for (var i = 0; i < highLodChannelCount; i++) {
      highLodMaterialChannels[i]
          = ReadDeadSpace1Channel_(br, valuesOffset, stringsOffset);
    }

    var lowLodMaterialChannels = new MtlbChannel[lowLodChannelCount];
    this.LowLodMaterialChannels = lowLodMaterialChannels;
    for (var i = 0; i < lowLodChannelCount; i++) {
      lowLodMaterialChannels[i]
          = ReadDeadSpace1Channel_(br, valuesOffset, stringsOffset);
    }
  }

  private void ReadDeadSpace3_(IBinaryReader br) {
    br.Position = 0x56;
    var channelCount = br.ReadUInt16();
    var tableOffset = br.ReadUInt16();
    br.Position += 2;
    var valuesOffset = br.ReadUInt16();
    br.Position += 2;
    var stringsOffset = br.ReadUInt16();
    br.Position += 2;

    this.Name = br.ScopedReadNullTerminatedStringAt(stringsOffset);

    var channels = new MtlbChannel[channelCount];
    for (var i = 0; i < channelCount; i++) {
      br.Position = tableOffset + 12 * i;
      channels[i] = ReadDeadSpace3Channel_(br, valuesOffset, stringsOffset);
    }

    this.HighLodMaterialChannels = channels;
    this.LowLodMaterialChannels = [];
  }

  private static MtlbChannel ReadDeadSpace1Channel_(
      IBinaryReader br,
      uint valuesOffset,
      uint stringsOffset) {
    var id = br.ReadUInt32();
    var category = (MtlbChannelCategory) br.ReadUInt32();

    var typeString
        = br.ScopedReadNullTerminatedStringAt(stringsOffset + br.ReadUInt32());
    var type = typeString.ToMtlbChannelType();

    var unk0 = br.ReadUInt32();
    var unk1 = br.ReadUInt32();

    var valueOffset = valuesOffset + br.ReadUInt32();
    var path
        = br.ScopedReadNullTerminatedStringAt(stringsOffset + br.ReadUInt32());

    return CreateChannel_(br,
                          category,
                          type,
                          valueOffset,
                          path,
                          isDs3: false);
  }

  private static MtlbChannel ReadDeadSpace3Channel_(
      IBinaryReader br,
      ushort valuesOffset,
      ushort stringsOffset) {
    var id = br.ReadUInt32();
    var category = (MtlbChannelCategory) br.ReadUInt16();
    var valueOffset = (uint) (valuesOffset + br.ReadUInt16());

    var typeString = br.ScopedReadNullTerminatedStringAt(
        (uint) (stringsOffset + br.ReadUInt16()));
    var type = typeString.ToMtlbChannelType();

    var path = br.ScopedReadNullTerminatedStringAt(
        (uint) (stringsOffset + br.ReadUInt16()));

    return CreateChannel_(br,
                          category,
                          type,
                          valueOffset,
                          path,
                          isDs3: true);
  }

  private static MtlbChannel CreateChannel_(
      IBinaryReader br,
      MtlbChannelCategory category,
      MtlbChannelType type,
      uint valueOffset,
      string path,
      bool isDs3) {
    Vector4? colorValues = null;
    Vector2i? idValues = null;
    uint? textureId = null;

    if (category == MtlbChannelCategory.Sampler || type.IsSampler()) {
      if (isDs3) {
        textureId = br.ScopedReadAt(valueOffset, br.ReadUInt32);
      } else {
        idValues = br.ScopedReadAt(valueOffset, () => br.ReadNew<Vector2i>());
        textureId = (uint) idValues[1];
      }
    } else {
      colorValues = br.ScopedReadAt(
          valueOffset,
          () => isDs3
              ? ReadDs3Vector_(br, (int) category)
              : br.ReadVector4());
    }

    return new MtlbChannel {
        MtlbChannelCategory = category,
        Type = type,
        ColorValues = colorValues,
        IdValues = idValues,
        TextureId = textureId,
        Path = path,
    };
  }

  private static Vector4 ReadDs3Vector_(IBinaryReader br, int category)
    => category switch {
        0 => new Vector4(br.ReadSingle(), 0, 0, 0),
        1 => new Vector4(br.ReadSingle(), br.ReadSingle(), 0, 0),
        2 => new Vector4(br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), 0),
        _ => br.ReadVector4(),
    };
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