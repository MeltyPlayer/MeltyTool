using System.Numerics;
using System.Text;
using schema.binary;
using schema.binary.attributes;

namespace shockwave3d.schema.w3d;

public sealed class MeshDeclarationBlockData : INamedBlockData {
  public BlockType Type => BlockType.MESH_DECLARATION;

  public string Name { get; set; } = string.Empty;

  public uint ChainAttributes { get; set; }
  public ShaderMeshData[] MeshData { get; set; } = [];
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

  public void Read(IBinaryReader br) {
    this.Name = ReadU16String_(br);
    this.ChainAttributes = br.ReadUInt32();
    uint shaderCount = br.ReadUInt32();

    this.MeshData = new ShaderMeshData[shaderCount];
    for (int i = 0; i < shaderCount; i++) {
      var shaderMesh = new ShaderMeshData();
      shaderMesh.Read(br);
      this.MeshData[i] = shaderMesh;
    }

    uint shadingDescCount = br.ReadUInt32();
    this.ShadingDescriptions = new ShadingDescriptionData[shadingDescCount];
    for (int i = 0; i < shadingDescCount; i++) {
      var desc = new ShadingDescriptionData {
          MaterialName = ReadU16String_(br),
          ShaderNames = new string[shaderCount],
      };
      for (int s = 0; s < shaderCount; s++) {
        desc.ShaderNames[s] = ReadU16String_(br);
      }
      this.ShadingDescriptions[i] = desc;
    }

    this.BoundingSphereCenter = new Vector3(
        br.ReadSingle(),
        br.ReadSingle(),
        br.ReadSingle());
    this.BoundingSphereRadius = br.ReadSingle();

    this.DefaultInverseQuantizationFactor = br.ReadSingle();
    this.PositionInverseQuantizationFactor = br.ReadSingle();
    this.TexCoordInverseQuantizationFactor = br.ReadSingle();
    this.NormalInverseQuantizationFactor = br.ReadSingle();
    this.NormalPhiInverseQuantizationFactor = br.ReadSingle();
    this.BoneWeightInverseQuantizationFactor = br.ReadSingle();
    this.TotalMaxResolution = br.ReadUInt32();
  }

  public void Write(IBinaryWriter ew) {
    WriteU16String_(ew, this.Name);
    ew.WriteUInt32(this.ChainAttributes);
    ew.WriteUInt32((uint) this.MeshData.Length);
    foreach (var shaderMesh in this.MeshData) {
      shaderMesh.Write(ew);
    }

    ew.WriteUInt32((uint) this.ShadingDescriptions.Length);
    foreach (var desc in this.ShadingDescriptions) {
      WriteU16String_(ew, desc.MaterialName);
      foreach (var shaderName in desc.ShaderNames) {
        WriteU16String_(ew, shaderName);
      }
    }

    ew.WriteSingle(this.BoundingSphereCenter.X);
    ew.WriteSingle(this.BoundingSphereCenter.Y);
    ew.WriteSingle(this.BoundingSphereCenter.Z);
    ew.WriteSingle(this.BoundingSphereRadius);

    ew.WriteSingle(this.DefaultInverseQuantizationFactor);
    ew.WriteSingle(this.PositionInverseQuantizationFactor);
    ew.WriteSingle(this.TexCoordInverseQuantizationFactor);
    ew.WriteSingle(this.NormalInverseQuantizationFactor);
    ew.WriteSingle(this.NormalPhiInverseQuantizationFactor);
    ew.WriteSingle(this.BoneWeightInverseQuantizationFactor);
    ew.WriteUInt32(this.TotalMaxResolution);
  }

  private static string ReadU16String_(IBinaryReader br) {
    ushort len = br.ReadUInt16();
    byte[] bytes = br.ReadBytes(len);
    return Encoding.ASCII.GetString(bytes);
  }

  private static void WriteU16String_(IBinaryWriter bw, string value) {
    byte[] bytes = Encoding.ASCII.GetBytes(value);
    bw.WriteUInt16((ushort) bytes.Length);
    bw.WriteBytes(bytes);
  }
}

public sealed class ShadingDescriptionData {
  public string MaterialName { get; set; } = string.Empty;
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
