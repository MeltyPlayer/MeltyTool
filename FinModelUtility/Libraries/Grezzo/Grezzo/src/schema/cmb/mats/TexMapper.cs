using fin.schema.color;

using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.cmb.mats;

[BinarySchema]
public sealed partial record TexMapper : IBinaryConvertible {
  public short textureId { get; set; }

  [PadStart(2)]
  public TextureMinFilter minFilter;
  public TextureMagFilter magFilter;
  public TextureWrapMode wrapS;
  public TextureWrapMode wrapT;
  public float minLodBias;
  public float lodBias;
  public Rgba32 BorderColor { get; private set; } = new();
}