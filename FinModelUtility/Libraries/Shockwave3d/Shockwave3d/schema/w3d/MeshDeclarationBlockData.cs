using System.Numerics;
using schema.binary;
using schema.binary.attributes;

namespace shockwave3d.schema.w3d;

[BinarySchema]
public sealed partial class MeshDeclarationBlockData : INamedBlockData {
  [Skip]
  public BlockType Type => BlockType.MESH_DECLARATION;

  [StringLengthSource(SchemaIntegerType.UINT16)]
  public string Name { get; set; }

  public uint Version { get; set; }

  private uint shaderCount_;

  [RSequenceLengthSource(nameof(shaderCount_))]
  public ShaderMeshData[] MeshData { get; set; }

  [SequenceLengthSource(SchemaIntegerType.UINT32)]
  public W3dString[] TexLayerNames { get; set; }

  [RSequenceLengthSource(nameof(shaderCount_))]
  public W3dString[] ShaderNames { get; set; }

  [StringLengthSource(SchemaIntegerType.UINT16)]
  public string MeshGroupName { get; set; }

  [RSequenceLengthSource(nameof(shaderCount_))]
  public W3dString[] MaterialNames { get; set; }

  public uint MeshAttributes { get; set; }
  public uint BoneCount { get; set; }

  public Vector3 BoundingSphereCenter { get; set; }
  public float BoundingSphereRadius { get; set; }

  public float PositionInverseQuantizationFactor { get; set; }
  public float NormalInverseQuantizationFactor { get; set; }
  public float TexCoordInverseQuantizationFactor { get; set; }
  public float DiffuseColorInverseQuantizationFactor { get; set; }
  public float SpecularColorInverseQuantizationFactor { get; set; }
}

[BinarySchema]
public sealed partial class ShaderMeshData : IBinaryConvertible {
  public uint NormalCount { get; set; }
  public uint FaceCount { get; set; }
  public uint DiffuseColorCount { get; set; }
  public uint SpecularColorCount { get; set; }
  public uint TexCoordCount { get; set; }
  public uint MeshAttributes { get; set; }
}