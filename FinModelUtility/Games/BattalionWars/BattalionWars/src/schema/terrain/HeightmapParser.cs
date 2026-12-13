using CommunityToolkit.HighPerformance;

using fin.data;
using fin.schema.color;

using schema.binary;
using schema.binary.attributes;

namespace modl.schema.terrain;

public partial class HeightmapParser : IBwHeightmap {
  // TODO: Write this in a more schema way instead

  private readonly TerrData terrData_;

  public const int tilesPerChunkAxis = 4;
  public const int tilesPerChunk = tilesPerChunkAxis * tilesPerChunkAxis;

  public const int pointsPerTileAxis = 4;
  public const int pointsPerTile = pointsPerTileAxis * pointsPerTileAxis;

  public const float chunkSize = 12;
  // Terrain chunks span 64 world units across 12 grid intervals (4 tiles * 16 units),
  // giving xyScale = 16 / 3 = 5.33333349f (0x40AAAAAB):
  //   main.dol file 0x1DB378 (RAM 0x801DE378), const file 0x2BDAD8 (RAM 0x802C0AD8);
  //   chunk grid 1/64f constants at file 0x2BDE38..0x2BDE94 (RAM 0x802C0E38..0x802C0E94),
  //   used at file 0x1E3AB8 (RAM 0x801E6AB8) and file 0x1E4994 (RAM 0x801E7994).
  public const float overallScale = 16f / 3f;
  public const float xyScale = overallScale;
  // Tile vertex ushort heights are scaled by 1/16 = 0.0625f (0x3D800000):
  //   main.dol file 0x1B53F8..0x1B5420 (RAM 0x801B83F8..0x801B8420),
  //   const file 0x2BCA78 (RAM 0x802BFA78); quad height lookup at
  //   file 0x1B33B0..0x1B3438 (RAM 0x801B63B0..0x801B6438), const file 0x2BC9E8 (RAM 0x802BF9E8).
  public const float zScale = 1f / 16f;

  public Grid<IBwHeightmapChunk?> Chunks { get; }

  public HeightmapParser(TerrData terrData,
                         byte[] tilemapBytes,
                         byte[] tilesBytes) {
    this.terrData_ = terrData;
    var chunkCountX = terrData.ChunkCountX;
    var chunkCountY = terrData.ChunkCountY;

    this.Chunks = new(chunkCountX, chunkCountY);

    SchemaTilemapDefinition[] tilemapDefinitions;
    {
      using var tilemapEr =
          new SchemaBinaryReader(new MemoryStream(tilemapBytes),
                                 Endianness.BigEndian);
      tilemapDefinitions =
          tilemapEr.ReadNews<SchemaTilemapDefinition>(
              chunkCountX * chunkCountY);
    }

    SchemaTile[] schemaTiles;
    {
      using var tilesEr =
          new SchemaBinaryReader(new MemoryStream(tilesBytes),
                                 Endianness.BigEndian);
      var schemaTileCount = tilesBytes.Length / 180;
      schemaTiles = tilesEr.ReadNews<SchemaTile>(schemaTileCount);
    }

    var totalWidth = chunkSize * chunkCountX;
    var totalHeight = chunkSize * chunkCountY;

    for (var chunkY = 0; chunkY < chunkCountY; ++chunkY) {
      for (var chunkX = 0; chunkX < chunkCountX; ++chunkX) {
        var tilemapDefinition =
            tilemapDefinitions[chunkY * chunkCountX + chunkX];
        if (tilemapDefinition.Unknown != 1) {
          continue;
        }

        var offset = tilemapDefinition.Offset;

        var chunk = new BwHeightmapChunk();
        this.Chunks[chunkX, chunkY] = chunk;

        for (var tileY = 0; tileY < tilesPerChunkAxis; ++tileY) {
          for (var tileX = 0; tileX < tilesPerChunkAxis; ++tileX) {
            var tile = new BwHeightmapTile();
            chunk.Tiles[tileX, tileY] = tile;

            var tileOffset = 4 * tileY + tileX;
            var schemaTile = schemaTiles[16 * offset + tileOffset];

            tile.Schema = schemaTile;
            tile.MatlIndex = schemaTile.MatlIndex;

            for (var pointY = 0; pointY < pointsPerTileAxis; ++pointY) {
              for (var pointX = 0; pointX < pointsPerTileAxis; ++pointX) {
                var point = new BwHeightmapPoint();

                GetWorldPosition(terrData.ChunkCountX, terrData.ChunkCountY, chunkX, chunkY, tileX, tileY, pointX, pointY, out var worldX, out var worldY);
                point.X = worldX;
                point.Y = worldY;

                var pointOffset = pointY * 4 + pointX;

                point.Height = zScale * schemaTile.Heights[pointOffset];
                point.LightColor = schemaTile.LightColors[pointOffset];

                tile.Points[pointX, pointY] = point;
              }
            }
          }
        }
      }
    }
  }

  public static void GetWorldPosition(
      int chunkCountX, int chunkCountY,
      int chunkX, int chunkY,
      int tileX, int tileY,
      int pointX, int pointY,
      out float worldX, out float worldY) {
    worldX = xyScale *
             (4 * 3 * chunkX + 3 * tileX + pointX -
              chunkSize * chunkCountX / 2);
    worldY = xyScale *
             (4 * 3 * chunkY + 3 * tileY + pointY -
              chunkSize * chunkCountY / 2);
  }

  public static void GetIndices(
      float worldX, float worldY,
      int chunkCountX, int chunkCountY,
      out int chunkX, out int chunkY,
      out int tileX, out int tileY,
      out int pointX, out int pointY) {
    var localX = (int) MathF.Round(worldX / xyScale + chunkSize * chunkCountX / 2);
    var localY = (int) MathF.Round(worldY / xyScale + chunkSize * chunkCountY / 2);

    GridToIndices_(localX,
                   localY,
                   out chunkX,
                   out chunkY,
                   out tileX,
                   out tileY,
                   out pointX,
                   out pointY);
  }

  private static void GridToIndices_(
      int localX,
      int localY,
      out int chunkX,
      out int chunkY,
      out int tileX,
      out int tileY,
      out int pointX,
      out int pointY) {
    pointX = localX % 3;
    pointY = localY % 3;

    tileX = ((localX - pointX) / 3) % 4;
    tileY = ((localY - pointY) / 3) % 4;

    chunkX = (localX - 3 * tileX - pointX) / 12;
    chunkY = (localY - 3 * tileY - pointY) / 12;
  }

  public float GetHeightAtPosition(float worldX, float worldY) {
    // Bilinearly interpolate within the 4x4 tile points per main.dol
    // file 0x1B2ED8..0x1B2FEC (RAM 0x801B5ED8..0x801B5FEC).
    var gridX = worldX / xyScale + chunkSize * this.terrData_.ChunkCountX / 2;
    var gridY = worldY / xyScale + chunkSize * this.terrData_.ChunkCountY / 2;

    var localX = (int) MathF.Floor(gridX);
    var localY = (int) MathF.Floor(gridY);
    if (localX < 0 ||
        localY < 0 ||
        localX >= chunkSize * this.terrData_.ChunkCountX ||
        localY >= chunkSize * this.terrData_.ChunkCountY) {
      return 0;
    }

    var fracX = gridX - localX;
    var fracY = gridY - localY;

    GridToIndices_(localX,
                   localY,
                   out var chunkX,
                   out var chunkY,
                   out var tileX,
                   out var tileY,
                   out var pointX,
                   out var pointY);

    var chunk = this.Chunks[chunkX, chunkY];
    if (chunk == null) {
      return 0;
    }

    var points = chunk.Tiles[tileX, tileY].Points;
    var h00 = points[pointX, pointY].Height;
    var h10 = points[pointX + 1, pointY].Height;
    var h01 = points[pointX, pointY + 1].Height;
    var h11 = points[pointX + 1, pointY + 1].Height;

    var h0 = h00 + fracX * (h10 - h00);
    var h1 = h01 + fracX * (h11 - h01);
    return h0 + fracY * (h1 - h0);
  }

  [BinarySchema]
  private partial struct SchemaTilemapDefinition : IBinaryConvertible {
    public SchemaTilemapDefinition() {}

    [PadStart(1)]
    public byte Unknown { get; private set; }

    public ushort Offset { get; private set; }
  }

  [BinarySchema]
  public sealed partial class SchemaTile : IBinaryConvertible {
    public ushort[] Heights { get; } = new ushort[16];
    public Rgba32[] LightColors { get; } = new Rgba32[16];
    public TileUvs[] SurfaceTextureUvsFromFirstRow { get; } = new TileUvs[4];
    public TileUvs[] DetailTextureUvs { get; } = new TileUvs[16];
    public uint MatlIndex { get; private set; }

    public void Read(IBinaryReader br) {
      br.ReadUInt16s(this.Heights);
      br.ReadBytes(this.LightColors.AsSpan().Cast<Rgba32, byte>());
      br.ReadUInt16s(this.SurfaceTextureUvsFromFirstRow.AsSpan()
                         .Cast<TileUvs, ushort>());
      br.ReadUInt16s(this.DetailTextureUvs.AsSpan()
                         .Cast<TileUvs, ushort>());
      this.MatlIndex = br.ReadUInt32();
    }
  }

  [BinarySchema]
  public partial struct TileUvs : IBinaryConvertible {
    public ushort U { get; private set; }
    public ushort V { get; private set; }
  }

  private class BwHeightmapChunk : IBwHeightmapChunk {
    public Grid<IBwHeightmapTile> Tiles { get; } = new(4, 4);
  }

  private class BwHeightmapTile : IBwHeightmapTile {
    public Grid<BwHeightmapPoint> Points { get; } = new(4, 4);
    public uint MatlIndex { get; set; }

    public SchemaTile Schema { get; set; }
  }
}