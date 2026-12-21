using System.Globalization;

using schema.binary;
using schema.binary.attributes;

namespace hpcos.schema.geo;

/// <summary>
///   A mesh's entry in a GEO/GDT mesh table, without its vertex or strip
///   data.
/// </summary>
[BinarySchema]
[FixedSize(SIZE)]
public sealed partial class GeoMeshHeader : IBinaryDeserializable {
  public const int SIZE = 0xec;

  [RPosition]
  public long Offset { get; private set; }

  [SkipToPosition(0x04)]
  private int nameRelOffset_;

  [RAtPointer(nameof(nameRelOffset_), SelfRelative = true)]
  [NullTerminated]
  public string Name { get; private set; }

  [Ignore]
  private (int Index, string BaseName)? parsedName_;

  /// <summary>
  ///   Index of this mesh within the GEO's mesh table, which is only stored
  ///   as the "_X" suffix of the mesh's name. -1 if the name has no such
  ///   suffix.
  /// </summary>
  [Ignore]
  public int Index => this.GetParsedName_().Index;

  /// <summary>
  ///   The mesh's name without its "_X" index suffix, which is how the same
  ///   mesh is named across GEOs.
  /// </summary>
  [Ignore]
  public string BaseName => this.GetParsedName_().BaseName;

  [SkipToPosition(0x0c)]
  public int PositionCount { get; private set; }

  [RPosition]
  private long positionsPtrPos_;
  private int positionsRelOffset_;

  [RPosition]
  private long colorsPtrPos_;
  private int colorsRelOffset_;

  [SkipToPosition(0x74)]
  public int ColormapCount { get; private set; }

  [SkipToPosition(0x98)]
  [RPosition]
  private long texcoordsPtrPos_;
  private int texcoordsRelOffset_;

  [SkipToPosition(0xc4)]
  public GeoVertexFormat VertexFormat { get; private set; }

  public int PositionShift { get; private set; }
  public int StripGroupCount { get; private set; }

  [RPosition]
  private long stripGroupsPtrPos_;
  private int stripGroupsRelOffset_;

  [SkipToPosition(0xe0)]
  public int TexcoordCount { get; private set; }

  [Ignore]
  public long PositionsOffset => this.positionsPtrPos_ + this.positionsRelOffset_;

  [Ignore]
  public long ColorsOffset => this.colorsPtrPos_ + this.colorsRelOffset_;

  [Ignore]
  public long TexcoordsOffset => this.texcoordsPtrPos_ + this.texcoordsRelOffset_;

  [Ignore]
  public long StripGroupsOffset => this.stripGroupsPtrPos_ + this.stripGroupsRelOffset_;

  /// <summary>
  ///   Meshes without positions are collision meshes, which aren't supported
  ///   yet.
  /// </summary>
  [Ignore]
  public bool IsCollisionMesh => this.PositionCount == 0;

  [Ignore]
  public bool HasGeometry => !this.IsCollisionMesh && this.StripGroupCount > 0;

  /// <summary>
  ///   Size of each position, along with its normal if it has one.
  /// </summary>
  [Ignore]
  public int PositionStride
    => (this.VertexFormat.HasFlag(GeoVertexFormat.FLOAT_POSITIONS) ? 12 : 6) +
       (this.VertexFormat.HasFlag(GeoVertexFormat.S16_NORMALS) ? 6
        : this.VertexFormat.HasFlag(GeoVertexFormat.S8_NORMALS) ? 4
        : 0);

  [Ignore]
  public int TexcoordStride
    => this.VertexFormat.HasFlag(GeoVertexFormat.S16_TEXCOORDS) ? 4
        : this.VertexFormat.HasFlag(GeoVertexFormat.FLOAT_TEXCOORDS) ? 8
        : 0;

  private (int Index, string BaseName) GetParsedName_() {
    if (this.parsedName_ is { } cached) {
      return cached;
    }

    int indexSeparator = this.Name.LastIndexOf('_');
    (int Index, string BaseName) parsed;
    if (indexSeparator >= 0 &&
        int.TryParse(this.Name.AsSpan(indexSeparator + 1),
                     NumberStyles.None,
                     CultureInfo.InvariantCulture,
                     out int index)) {
      parsed = (index, this.Name[..indexSeparator]);
    } else {
      parsed = (-1, this.Name);
    }

    this.parsedName_ = parsed;
    return parsed;
  }
}
