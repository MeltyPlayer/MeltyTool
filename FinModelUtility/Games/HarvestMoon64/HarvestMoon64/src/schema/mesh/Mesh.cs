using schema.binary;
using schema.binary.attributes;

namespace hm64.schema.mesh;

[BinarySchema]
[PositionScope]
public partial class Mesh : IBinaryDeserializable, IChildOf<Map> {
  public Map Parent { get; set; }

  [Ignore]
  private int MaxTileIndex_ => this.Parent.Grid.TileIndices.Max(t => t.Value);

  [RPointersToElements(SchemaIntegerType.UINT32)]
  [RSequenceLength(nameof(MaxTileIndex_))]
  public TileDefinition[] TileDefinitions { get; set; }
}