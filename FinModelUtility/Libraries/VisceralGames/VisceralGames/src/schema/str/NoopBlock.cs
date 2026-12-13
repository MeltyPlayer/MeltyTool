using schema.binary;
using schema.binary.attributes;

namespace visceral.schema.str;

[BinarySchema]
public sealed partial class OptionsBlock : IBlock {
  [RUntilEof]
  public byte[] Data { get; set; } = [];

  [Ignore]
  public BlockType Type => BlockType.Options;
}

[BinarySchema]
public sealed partial class PaddingBlock : IBlock {
  [RUntilEof]
  public byte[] Data { get; set; } = [];

  [Ignore]
  public BlockType Type => BlockType.Padding;
}