using schema.binary;
using schema.binary.attributes;

namespace shockwave3d.schema.w3d;

[BinarySchema]
public sealed partial class TextureDeclarationBlockData : IBlockData {
  [Ignore]
  public BlockType Type => BlockType.TEXTURE_DECLARATION;
}