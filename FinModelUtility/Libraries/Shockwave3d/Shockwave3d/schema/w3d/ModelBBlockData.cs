using schema.binary;
using schema.binary.attributes;

namespace shockwave3d.schema.w3d;

[BinarySchema]
public sealed partial class ModelBBlockData : INamedBlockData {
  [Ignore]
  public BlockType Type => BlockType.MODEL_B;

  [StringLength(SchemaIntegerType.UINT16)]
  public string Name { get; set; }

  [RUntilEof]
  public byte[] Data { get; set; }
}