using schema.binary;
using schema.binary.attributes;

namespace visceral.schema.str.content;

[BinarySchema]
public sealed partial class ContentBlock : IBlock {
  public ContentType ContentType { get; set; }

  [SwitchOn(nameof(ContentType))]
  [SwitchCase(ContentType.Header, typeof(FileInfo))]
  [SwitchCase(ContentType.Data, typeof(UncompressedData))]
  [SwitchCase(ContentType.CompressedData, typeof(RefPackCompressedData))]
  public IContent Data { get; set; }

  [Ignore]
  public BlockType Type => BlockType.Content;

  public override string ToString() => $"[{this.ContentType}]: {this.Data}";
}