using System.Numerics;
using schema.binary;
using schema.binary.attributes;

namespace shockwave3d.schema.w3d;

[BinarySchema]
public sealed partial class NodeBlockData : INamedBlockData {
  [Skip]
  public BlockType Type => BlockType.NODE;

  [StringLengthSource(SchemaIntegerType.UINT16)]
  public string Name { get; set; }

  [StringLengthSource(SchemaIntegerType.UINT16)]
  public string Parent { get; set; }

  [StringLengthSource(SchemaIntegerType.UINT16)]
  public string Params { get; set; }

  public Matrix4x4 Transform { get; set; }

  [StringLengthSource(SchemaIntegerType.UINT16)]
  public string MeshName { get; set; }

  [StringLengthSource(SchemaIntegerType.UINT16)]
  public string UnkName { get; set; }

  private readonly uint shaderCount_ = 1;

  [StringLengthSource(SchemaIntegerType.UINT16)]
  public string ShaderName { get; set; }
}