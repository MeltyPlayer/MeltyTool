using fin.util.asserts;

using schema.binary;
using schema.binary.attributes;

namespace modl.schema.terrain.bw1;

[BinarySchema]
[ChunkLoop]
public sealed partial class Bw2Terrain : IBwTerrain, IBinaryConvertible {
  // Section tags are stored little-endian reversed on disk ("TERR", "CHNK", "CMAP", "MATL").
  [Chunk("RRET")]
  public TerrData? Terr { get; set; }

  [Chunk("KNHC")]
  public RawTerrainChunkData? Chnk { get; set; }

  [Chunk("PAMC")]
  public RawTerrainChunkData? Cmap { get; set; }

  [Chunk("LTAM")]
  public MatlTerrainChunkData? Matl { get; set; }

  [Ignore]
  private IBwHeightmap? heightmap_;

  [Ignore]
  public IBwHeightmap Heightmap {
    get {
      if (this.heightmap_ == null) {
        Asserts.Equal(this.Terr!.MaterialCount, this.Matl!.Materials.Length);
        this.heightmap_ = new HeightmapParser(
            this.Terr,
            this.Cmap!.Bytes,
            this.Chnk!.Bytes);
      }

      return this.heightmap_;
    }
  }

  [Ignore]
  public IList<BwHeightmapMaterial> Materials => this.Matl!.Materials;
}