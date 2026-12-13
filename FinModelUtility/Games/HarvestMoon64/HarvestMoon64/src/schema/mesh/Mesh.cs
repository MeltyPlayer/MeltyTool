using schema.binary;
using schema.binary.attributes;

namespace hm64.schema.mesh;

[BinarySchema]
[BasePositionScope]
public partial class Mesh : IBinaryDeserializable {
  [InjectFromContext]
  private Grid grid_ { get; set; }

  [Ignore]
  private int MaxTileIndex_ => this.grid_.TileIndices.Max(t => t.Value);

  [RPointersToElements(IntegerType.UInt32)]
  [RElementCount(nameof(MaxTileIndex_))]
  public TileDefinition[] TileDefinitions { get; set; }
}