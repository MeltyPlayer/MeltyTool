using schema.binary;
using schema.binary.attributes;

namespace shockwave3d.schema.w3d;

[BinarySchema]
public sealed partial class TextureDataBlockData : INamedBlockData {
  [Ignore]
  public BlockType Type => BlockType.TEXTURE_DATA;

  [StringLength(SchemaIntegerType.UINT16)]
  public string Name { get; set; }

  public byte ImageType { get; set; }

  [RUntilEof]
  public byte[] Bytes { get; set; }
}