using System.Numerics;
using schema.binary;
using schema.binary.attributes;

namespace shockwave3d.schema.w3d;

[BinarySchema]
public sealed partial class NodeBlockData : INamedBlockData {
  [Ignore]
  public BlockType Type => BlockType.NODE;

  [CharCount(SchemaIntegerType.UInt16)]
  public string Name { get; set; }

  [CharCount(SchemaIntegerType.UInt16)]
  public string Parent { get; set; }

  [CharCount(SchemaIntegerType.UInt16)]
  public string Params { get; set; }

  public Matrix4x4 Transform { get; set; }

  [CharCount(SchemaIntegerType.UInt16)]
  public string MeshName { get; set; }

  [CharCount(SchemaIntegerType.UInt16)]
  public string UnkName { get; set; }

  private readonly uint shaderCount_ = 1;

  [CharCount(SchemaIntegerType.UInt16)]
  public string ShaderName { get; set; }
}