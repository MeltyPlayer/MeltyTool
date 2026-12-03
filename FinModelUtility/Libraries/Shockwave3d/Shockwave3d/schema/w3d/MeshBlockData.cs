using schema.binary;
using schema.binary.attributes;

namespace shockwave3d.schema.w3d;

[BinarySchema]
public sealed partial class MeshBlockData : INamedBlockData {
  [Skip]
  public BlockType Type => BlockType.MESH;

  [StringLengthSource(SchemaIntegerType.UINT16)]
  public string Name { get; set; }
  
  public uint Unk0 { get; set; }
  public uint Unk1 { get; set; }
  public uint Unk2 { get; set; }
  public uint Unk3 { get; set; }
  public uint Unk4 { get; set; }

  [RSequenceUntilEndOfStream]
  public byte[] MeshBytes { get; set; }
}