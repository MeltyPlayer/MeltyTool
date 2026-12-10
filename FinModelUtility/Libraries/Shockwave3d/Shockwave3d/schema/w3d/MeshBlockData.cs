using schema.binary;
using schema.binary.attributes;

namespace shockwave3d.schema.w3d;

[BinarySchema]
public sealed partial class MeshBlockData : INamedBlockData {
  [Ignore]
  public BlockType Type => BlockType.MESH;

  [StringLength(SchemaIntegerType.UINT16)]
  public string Name { get; set; }

  public uint ResolutionCount { get; set; }

  [RUntilEof]
  public byte[] MeshBytes { get; set; }
}