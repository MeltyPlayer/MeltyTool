using fin.compression;
using fin.util.asserts;

using schema.binary;
using schema.binary.attributes;

namespace modl.schema.terrain.bw1;

[BinarySchema]
[StreamTransform<GZipBinaryTransform>]
[Chunks]
[Assert(nameof(AreMaterialCountsValid_))]
public sealed partial class Bw2Terrain : IBwTerrain, IBinaryConvertible {
  // Section tags are stored little-endian reversed on disk ("TERR", "CHNK", "CMAP", "MATL").
  [ChunkCase("RRET")]
  public partial TerrData? Terr { get; }

  [ChunkCase("KNHC")]
  public partial RawTerrainChunkData? Chnk { get; }

  [ChunkCase("PAMC")]
  public partial RawTerrainChunkData? Cmap { get; }

  [ChunkCase("LTAM")]
  public partial MatlTerrainChunkData? Matl { get; }

  [ChunkDefault]
  public partial IReadOnlyList<ChunkEntry<string, byte[]>> UnknownChunks { get; }

  private bool AreMaterialCountsValid_()
    => this.Terr != null &&
       this.Matl != null &&
       this.Terr.MaterialCount == this.Matl.Materials.Length;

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