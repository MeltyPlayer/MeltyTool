using schema.binary;

namespace ttyd.schema.model.blocks;

[BinarySchema]
public sealed partial class Polygon : IBinaryConvertible {
  public int VertexBaseIndex { get; set; }
  public uint VertexCount { get; set; }
}