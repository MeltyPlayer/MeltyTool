using schema.binary;
using schema.binary.attributes;

namespace shockwave3d.schema.w3d;

[BinarySchema]
public sealed partial class TextureDataBlockData : IBlockData {
  [Skip]
  public BlockType Type => BlockType.TEXTURE_DATA;

  public W3dString Name { get; set; }

  public byte ImageType { get; set; }

  [RSequenceUntilEndOfStream]
  public byte[] Bytes { get; set; }
}