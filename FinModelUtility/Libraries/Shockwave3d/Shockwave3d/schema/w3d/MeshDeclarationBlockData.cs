using System.Numerics;
using schema.binary;
using schema.binary.attributes;

namespace shockwave3d.schema.w3d;

[BinarySchema]
[ProvideToContext]
public sealed partial class MeshDeclarationBlockData
    : INamedBlockData, IBinaryConvertible {
  [Ignore]
  public BlockType Type => BlockType.MESH_DECLARATION;

  [StringByteCount<ushort>]
  [StringEncoding(TextEncoding.Ascii)]
  public string Name { get; set; } = string.Empty;

  public uint ChainAttributes { get; set; }

  [WElementCountOf(nameof(MeshData))]
  internal uint ShaderCount { get; private set; }

  [RElementCount(nameof(ShaderCount))]
  public ShaderMeshData[] MeshData { get; set; } = [];

  [ElementCount<uint>]
  public ShadingDescriptionData[] ShadingDescriptions { get; set; } = [];

  public Vector3 BoundingSphereCenter { get; set; }
  public float BoundingSphereRadius { get; set; }

  public float DefaultInverseQuantizationFactor { get; set; }
  public float PositionInverseQuantizationFactor { get; set; }
  public float TexCoordInverseQuantizationFactor { get; set; }
  public float NormalInverseQuantizationFactor { get; set; }
  public float NormalPhiInverseQuantizationFactor { get; set; }
  public float BoneWeightInverseQuantizationFactor { get; set; }
  public uint TotalMaxResolution { get; set; }
}

[BinarySchema]
public sealed partial class ShadingDescriptionData : IBinaryConvertible {
  [InjectFromContext]
  private MeshDeclarationBlockData parent_ { get; set; } = null!;

  [StringByteCount<ushort>]
  [StringEncoding(TextEncoding.Ascii)]
  public string MaterialName { get; set; } = string.Empty;

  [RElementCount(nameof(parent_.ShaderCount))]
  [StringByteCount<ushort>]
  [StringEncoding(TextEncoding.Ascii)]
  public string[] ShaderNames { get; set; } = [];
}

[BinarySchema]
public sealed partial class ShaderMeshData : IBinaryConvertible {
  public uint MaxPositionCount { get; set; }
  public uint MaxFaceCount { get; set; }
  public uint MaxNormalCount { get; set; }
  public uint ResolutionCount { get; set; }
  public uint Unknown { get; set; }
  public uint VertexAttributes { get; set; }
}
