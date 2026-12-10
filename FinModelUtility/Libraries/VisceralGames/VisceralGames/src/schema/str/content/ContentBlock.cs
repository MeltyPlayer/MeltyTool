using fin.schema.data;

using schema.binary;
using schema.binary.attributes;

namespace visceral.schema.str.content;

[BinarySchema]
public sealed partial class ContentBlock : IBlock {
  public SwitchMagicWrapper<ContentType, IContent> Impl { get; }
    = new(br => (ContentType) br.ReadUInt32(),
          (bw, magic) => bw.WriteUInt32((uint) magic),
          magic => magic switch {
              ContentType.Header         => new FileInfo(),
              ContentType.Data           => new UncompressedData(),
              ContentType.CompressedData => new RefPackCompressedData(),
              _                          => throw new ArgumentOutOfRangeException(nameof(magic), magic, null)
          });

  [Ignore]
  public BlockType Type => BlockType.Content;

  public override string ToString() => this.Impl.ToString();
}