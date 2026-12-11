using schema.binary;
using schema.binary.attributes;

namespace shockwave3d.schema.w3d;

[BinarySchema]
public sealed partial class ModelBBlockData : INamedBlockData {
  [Ignore]
  public BlockType Type => BlockType.MODEL_B;

  [CharCount(SchemaIntegerType.UInt16)]
  public string Name { get; set; }

  [RUntilEof]
  public byte[] Data { get; set; }
}