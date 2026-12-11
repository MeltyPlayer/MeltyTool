using System.Numerics;

using fin.schema.vector;

using schema.binary;

namespace visceral.schema.mtlb;

public sealed class Mtlb : IBinaryDeserializable {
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
      br.Position = 0x10;
      var stringsLength = br.ReadUInt32();

      br.Position = 0x40;

      // TODO: These might be wrong
      var highLodChannelCount = br.ReadUInt16();
      var lowLodChannelCount = br.ReadUInt16();

      var valuesOffset = br.ReadUInt32();
      var stringsOffset = br.ReadUInt32();

      this.Name = br.ScopedReadAt(stringsOffset + stringsLength,
                               () => br.ReadNullTerminatedString());

      br.Position = 0x50;

      var readNewChannel =
          () => {
            var id = br.ReadUInt32();
            var category = (MtlbChannelCategory) br.ReadUInt32();

            var typeString = br.ScopedReadAt(stringsOffset + br.ReadUInt32(),
                                          () => br.ReadNullTerminatedString());
            var type = typeString.ToMtlbChannelType();

            var unk0 = br.ReadUInt32();
            var unk1 = br.ReadUInt32();

            var valueOffset = valuesOffset + br.ReadUInt32();
            Vector4? colorValues = null;
            Vector2i? idValues = null;
            if (category == MtlbChannelCategory.Sampler || type.IsSampler()) {
              idValues
                  = br.ScopedReadAt(valueOffset, () => br.ReadNew<Vector2i>());
            } else {
              colorValues = br.ScopedReadAt(valueOffset, br.ReadVector4);
            }

            var path = br.ScopedReadAt(stringsOffset + br.ReadUInt32(),
                                    br.ReadNullTerminatedString);

            return new MtlbChannel {
                MtlbChannelCategory = category,
                Type = type,
                ColorValues = colorValues,
                IdValues = idValues,
                Path = path,
            };
          };

      var highLodMaterialChannels
          = new MtlbChannel[highLodChannelCount];
      this.HighLodMaterialChannels = highLodMaterialChannels;
      for (var i = 0; i < highLodChannelCount; i++) {
        highLodMaterialChannels[i] = readNewChannel();
      }

      var lowLodMaterialChannels = new MtlbChannel[lowLodChannelCount];
      this.LowLodMaterialChannels = lowLodMaterialChannels;
      for (var i = 0; i < lowLodChannelCount; i++) {
        lowLodMaterialChannels[i] = readNewChannel();
      }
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
            or "g_Sampler"
            or "g_materialBaseMap"
            or "ColorTexture" => MtlbChannelType.DiffuseSampler,
        "g_blinkParams" => MtlbChannelType.g_blinkParams,
        "g_materialNormalMapScale" => MtlbChannelType
            .g_materialNormalMapScale,
        "g_skinPSParams" => MtlbChannelType.g_skinPSParams,
        "normalSampler"
            or "g_materialNormalMap"
            or "g_NormalMapSampler"
            or "normalMapSampler"
            or "norm_map_sampler"
            or "NormalTexture" => MtlbChannelType.NormalSampler,
        "OcclusionTexSampler"
            or "AoMapSampler" => MtlbChannelType.OcclusionSampler,
        "SelfIllumTexSampler"
            or "LightMapSampler" => MtlbChannelType.EmissiveSampler,
        "Shinnyness"
            or "g_SpecularExponent" => MtlbChannelType.Shininess,
        "SpecEnvMapSampler"
            or "g_materialSpecMap" => MtlbChannelType.SpecEnvMapSampler,
        "SpecularTexSampler"
            or "g_GlossMapSampler"
            or "specularMapSampler"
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
  public string Path { get; set; }
}