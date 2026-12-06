using schema.binary;
using schema.binary.attributes;

namespace shockwave3d.schema.w3d;

[BinarySchema]
public sealed partial class ModelBBlockData : INamedBlockData {
  [Skip]
  public BlockType Type => BlockType.MODEL_B;

  [StringLengthSource(SchemaIntegerType.UINT16)]
  public string Name { get; set; }

  [RSequenceUntilEndOfStream]
  public byte[] Data { get; set; }
}