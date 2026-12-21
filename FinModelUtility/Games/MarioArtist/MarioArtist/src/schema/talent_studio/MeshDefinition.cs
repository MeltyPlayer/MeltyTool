using schema.binary;
using schema.binary.attributes;


namespace marioartist.schema.talent_studio;

[BinarySchema]
public sealed partial class MeshDefinition : IBinaryConvertible {
  public uint[] MeshSegmentedAddresses { get; } = new uint[4];
  public byte[] Unk0 { get; } = new byte[4];

  public byte MeshSetId { get; set; }
  public byte UnkIndex { get; set; }

  public ushort Unk2 { get; set; }
  public uint[] Unk3 { get; } = new uint[3];
  public float[] Unk4 { get; } = new float[6];

  [StructOfArrays]
  public (uint Primitive, uint Vertex)[] DisplayListSegmentedAddresses {
    get;
  } = new (uint, uint)[13];

  public uint Unk5 { get; set; }
}