using schema.binary;
using schema.binary.attributes;

namespace hpcos.schema.geo;

/// <summary>
///   Header of a GameCube GEO file: its counts and tables, without any
///   texture or mesh data.
/// </summary>
[BinarySchema]
public sealed partial class GeoHeader : IBinaryDeserializable {
  public const byte SUPPORTED_VERSION = 0x10;
  private const int VERSION_OFFSET_ = 0x06;

  public static byte ReadVersion(IBinaryReader br) {
    br.Position = VERSION_OFFSET_;
    return br.ReadByte();
  }

  [SkipToPosition(VERSION_OFFSET_)]
  public byte Version { get; private set; }

  [RLogic]
  private void ValidateVersion_(IBinaryReader _) {
    if (this.Version != SUPPORTED_VERSION) {
      throw new NotSupportedException(
          $"Unsupported GEO version: 0x{this.Version:X2}");
    }
  }

  /// <summary>
  ///   Total number of meshes, including those stored in the GDT.
  /// </summary>
  [SkipToPosition(0x0c)]
  public int TotalMeshCount { get; private set; }

  [RPosition]
  private long meshesPtrPos_;

  private int meshesRelOffset_;

  /// <summary>
  ///   Offset of the GEO's mesh table, which only contains the meshes that
  ///   aren't stored in its GDT.
  /// </summary>
  [Ignore]
  public long MeshesOffset => this.meshesPtrPos_ + this.meshesRelOffset_;

  public int TextureCount { get; private set; }

  [RPosition]
  private long texturesPtrPos_;

  private int texturesRelOffset_;

  [Ignore]
  public long TexturesOffset => this.texturesPtrPos_ + this.texturesRelOffset_;

  // Only the first layout is used.
  [SkipToPosition(0x2c)]
  private int layoutCount_;

  private int firstLayoutRelOffset_;

  [Ignore]
  private bool HasLayout_ => this.layoutCount_ > 0;

  [RIf(nameof(HasLayout_))]
  [RAtPointer(nameof(firstLayoutRelOffset_), SelfRelative = true)]
  private GeoLayoutHeader_? firstLayout_;

  [SkipToPosition(0x64)]
  private int subfileCount_;

  private int subfilesRelOffset_;

  [RAtPointer(nameof(subfilesRelOffset_), SelfRelative = true)]
  [RElementCount(nameof(subfileCount_))]
  public GeoSubfile[] Subfiles { get; private set; } = [];

  [Ignore]
  public GeoLayoutObject[] LayoutObjects => this.firstLayout_?.Objects ?? [];

  [Ignore]
  private HashSet<int>? placedMeshIndices_;

  /// <summary>
  ///   Indices of the meshes that layout objects place.
  /// </summary>
  [Ignore]
  public IReadOnlySet<int> PlacedMeshIndices
    => this.placedMeshIndices_ ??= this.LayoutObjects
                                       .Select(o => o.MeshIndex)
                                       .Where(meshIndex => meshIndex >= 0)
                                       .ToHashSet();

  [BinarySchema]
  private sealed partial class GeoLayoutHeader_ : IBinaryDeserializable {
    [SkipToPosition(0x64)]
    private int objectCount_;

    private int objectsRelOffset_;

    [RAtPointer(nameof(objectsRelOffset_), SelfRelative = true)]
    [RElementCount(nameof(objectCount_))]
    public GeoLayoutObject[] Objects { get; private set; } = [];
  }
}
