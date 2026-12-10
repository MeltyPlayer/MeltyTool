using schema.binary;
using schema.binary.attributes;

namespace visceral.schema.str;

[BinarySchema]
public sealed partial class NoopBlock(BlockType type) : IBlock {
  [Ignore]
  public BlockType Type { get; } = type;
}