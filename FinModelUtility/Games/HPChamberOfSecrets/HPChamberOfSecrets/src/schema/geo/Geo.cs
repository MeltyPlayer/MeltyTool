using schema.binary;
using schema.binary.attributes;

namespace hpcos.schema.geo;

/// <summary>
///   A GameCube GEO file's header and texture headers. Meshes are read
///   separately, since some of them are stored in the GEO's GDT, and texture
///   data is read on demand (see GeoTexture.ToImage()).
/// </summary>
[BinarySchema]
public sealed partial class Geo : IBinaryDeserializable {
  public GeoHeader Header { get; } = new();

  [RAtPointer(nameof(Header.TexturesOffset))]
  [RElementCount(nameof(Header.TextureCount))]
  public GeoTexture[] Textures { get; private set; }
}
