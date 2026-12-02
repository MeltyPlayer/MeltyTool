using schema.binary;
using schema.binary.attributes;

namespace shockwave3d.schema.w3d;

[BinarySchema]
public sealed partial class ModelABlockData : IBlockData {
  [Skip]
  public BlockType Type => BlockType.MODEL_A;

  public W3dString Name { get; set; }
}