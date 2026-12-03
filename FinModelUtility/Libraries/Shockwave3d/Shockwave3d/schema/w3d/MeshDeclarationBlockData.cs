using schema.binary;
using schema.binary.attributes;

namespace shockwave3d.schema.w3d;

[BinarySchema]
public sealed partial class MeshDeclarationBlockData : INamedBlockData {
  [Skip]
  public BlockType Type => BlockType.MESH_DECLARATION;

  [StringLengthSource(SchemaIntegerType.UINT16)]
  public string Name { get; set; }
}