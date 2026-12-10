using fin.color;
using fin.model;

using schema.binary;
using schema.binary.attributes;

namespace sm64ds.schema.bmd;

/// <summary>
///   Shamelessly stolen from:
///   https://kuribo64.net/get.php?id=KBNyhM0kmNiuUBb3
/// </summary>
[BinarySchema]
public sealed partial class Material : IBinaryDeserializable {
  private uint nameOffset_;

  [NullTerminated]
  [RAtPosition(nameof(nameOffset_))]
  public string Name { get; set; }

  public int TextureId { get; set; }
  public int TexturePaletteId { get; set; }

  public FixedPointVector2 TextureScale { get; set; }
  public uint TextureRotation { get; set; }
  public FixedPointVector2 TextureTranslation { get; set; }

  public uint TextureParameters { get; set; }

  public uint PolygonAttributes { get; set; }

  [Ignore]
  public CullingMode CullMode
    => (this.PolygonAttributes & 0xC0) switch {
        0x00 => CullingMode.SHOW_NEITHER,
        0x40 => CullingMode.SHOW_BACK_ONLY,
        0x80 => CullingMode.SHOW_FRONT_ONLY,
        0xC0 => CullingMode.SHOW_BOTH,
    };

  [Ignore]
  public float Alpha {
    get {
      byte alpha = (byte) ((this.PolygonAttributes >> 13) & 0xF8);
      alpha |= (byte) (alpha >> 5);
      return alpha / 255f;
    }
  }

  private uint diffuseAmbientColors_;
  private uint specularEmissionColors_;

  [Ignore]
  public IColor DiffuseColor
    => ColorUtil.ParseBgr5A1((ushort) this.diffuseAmbientColors_);

  [Ignore]
  public IColor AmbientColor
    => ColorUtil.ParseBgr5A1((ushort) (this.diffuseAmbientColors_ >> 16));


  [Ignore]
  public IColor SpecularColor
    => ColorUtil.ParseBgr5A1((ushort) this.specularEmissionColors_);


  [Ignore]
  public IColor EmissionColor
    => ColorUtil.ParseBgr5A1((ushort) (this.specularEmissionColors_ >> 16));
}