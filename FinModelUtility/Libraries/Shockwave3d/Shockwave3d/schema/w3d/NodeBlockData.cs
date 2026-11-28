using schema.binary;
using schema.binary.attributes;

namespace shockwave3d.schema.w3d;

[BinarySchema]
public sealed partial class NodeBlockData : IBlockData {
  [Skip]
  public BlockType Type => BlockType.NODE;
}