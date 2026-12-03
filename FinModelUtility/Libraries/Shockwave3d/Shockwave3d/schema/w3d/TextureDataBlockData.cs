using schema.binary;
using schema.binary.attributes;

namespace shockwave3d.schema.w3d;

[BinarySchema]
public sealed partial class TextureDataBlockData : INamedBlockData {
  [Skip]
  public BlockType Type => BlockType.TEXTURE_DATA;

  [StringLengthSource(SchemaIntegerType.UINT16)]
  public string Name { get; set; }

  public byte ImageType { get; set; }

  [RSequenceUntilEndOfStream]
  public byte[] Bytes { get; set; }
}