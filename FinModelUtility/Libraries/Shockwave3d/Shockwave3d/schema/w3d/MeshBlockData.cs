using schema.binary;
using schema.binary.attributes;

namespace shockwave3d.schema.w3d;

[BinarySchema]
public sealed partial class MeshBlockData : INamedBlockData {
  [Skip]
  public BlockType Type => BlockType.MESH;

  [StringLengthSource(SchemaIntegerType.UINT16)]
  public string Name { get; set; }

  public uint ResolutionCount { get; set; }

  [RSequenceUntilEndOfStream]
  public byte[] MeshBytes { get; set; }
}