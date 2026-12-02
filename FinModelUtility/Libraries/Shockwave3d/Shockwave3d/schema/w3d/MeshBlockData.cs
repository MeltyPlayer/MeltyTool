using schema.binary;
using schema.binary.attributes;

using shockwave3d.api;

namespace shockwave3d.schema.w3d;

[BinarySchema]
public sealed partial class MeshBlockData : IBlockData {
  [Skip]
  public BlockType Type => BlockType.MESH;

  public W3dString Name { get; set; }
  public uint Unk0 { get; set; }
  public uint Unk1 { get; set; }
  public uint Unk2 { get; set; }
  public uint Unk3 { get; set; }
  public uint Unk4 { get; set; }

  [Skip]
  public W3dMesh Mesh { get; set; }

  [ReadLogic]
  private void ReadMesh_(IBinaryReader br) {
    var bytes = br.ReadBytes(br.Length - br.Position);
    //this.Mesh = W3dBaseMeshDecoder.DecodeBaseMesh(bytes);
  }
}