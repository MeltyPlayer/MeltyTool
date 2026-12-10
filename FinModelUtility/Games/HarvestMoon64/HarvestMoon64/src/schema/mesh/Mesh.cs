using schema.binary;
using schema.binary.attributes;

namespace hm64.schema.mesh;

[BinarySchema]
[PositionScope]
public partial class Mesh : IBinaryDeserializable {
  [Inject]
  private Grid grid_ { get; set; }

  [Ignore]
  private int MaxTileIndex_ => this.grid_.TileIndices.Max(t => t.Value);

  [RPointersToElements(SchemaIntegerType.UINT32)]
  [RSequenceLength(nameof(MaxTileIndex_))]
  public TileDefinition[] TileDefinitions { get; set; }
}