using schema.binary;
using schema.binary.attributes;

namespace visceral.schema.str.content;

[BinarySchema]
public sealed partial class UncompressedData : IContent {
  [RUntilEof]
  public byte[] Bytes { get; set; }
}