using fin.data.dictionaries;
using fin.schema;
using fin.util.asserts;

using modl.schema.modl.bw1.node;

using schema.binary;

namespace modl.schema.modl.bw1;

public sealed class Bw1Modl : IModl, IBinaryDeserializable {
  public List<IBwNode> Nodes { get; } = [];
  public ListDictionary<ushort, ushort> CnctParentToChildren { get; } = new();

  public void Read(IBinaryReader br) {
    {
      br.PushMemberEndianness(Endianness.LittleEndian);
      var filenameLength = br.ReadUInt32();
      br.Position += filenameLength;
      br.PopEndianness();
    }

    SectionHeaderUtil.AssertNameAndReadSize(br, "MODL", out var size);
    var expectedEnd = br.Position + size;

    // Loaded in main.dol: Modl_Load @ 0x801D3D08 (file 0x1D0D08), header swapped via 0x801B147C (file 0x1AE47C).
    br.PushMemberEndianness(Endianness.LittleEndian);
    var nodeCount = br.ReadUInt16();
    // Extra LOD count beyond LOD 0 (max 3 in BW1 .modl): 0x801D3DBC (file 0x1D0DBC).
    var additionalDataCount = br.ReadByte();

    var padding = br.ReadByte();

    // CNCT connection pair count (4 bytes per pair in CNCT): 0x801D3DC4 (file 0x1D0DC4), used at 0x801D3ECC (file 0x1D0ECC).
    var someCount = br.ReadUInt32();
    // Model bounding sphere (center.x, center.y, center.z, radius), stored at modl+0x08..0x14: 0x801D40D4..0x801D40F4 (file 0x1D10D4..0x1D10F4).
    var unknown0 = br.ReadSingles(4);

    // LOD switch distance floats (stored as raw f32 bits at modl+0xC0+4*i): 0x801D3DE0..0x801D3E08 (file 0x1D0DE0..0x1D0E08).
    var additionalData = br.ReadUInt32s(additionalDataCount);
    br.PopEndianness();

    // XMEM (8 bytes): read at 0x801D3E70..0x801D3E84 (file 0x1D0E70..0x1D0E84) and passed to stub 0x801D4F50 (blr @ file 0x1D1F50).
    this.SkipSection_(br, "XMEM");

    // Reads in nodes (bones)
    {
      this.Nodes.Clear();
      for (var i = 0; i < nodeCount; ++i) {
        var node = new Bw1Node(additionalDataCount);
        node.Read(br);
        this.Nodes.Add(node);
      }
    }

    // Reads in hierarchy, how nodes are "CoNneCTed" or "CoNCaTenated?"?
    {
      br.PushMemberEndianness(Endianness.LittleEndian);
      SectionHeaderUtil.AssertNameAndReadSize(br, "CNCT", out var cnctSize);
      var cnctCount = cnctSize / 4;

      this.CnctParentToChildren.Clear();
      for (var i = 0; i < cnctCount; ++i) {
        var parent = br.ReadUInt16();
        var child = br.ReadUInt16();

        this.CnctParentToChildren.Add(parent, child);
      }
      br.PopEndianness();
    }

    Asserts.Equal(expectedEnd, br.Position);
  }

  private void SkipSection_(IBinaryReader br, string sectionName) {
    SectionHeaderUtil.AssertNameAndReadSize(br, sectionName, out var size);
    var data = br.ReadBytes((int) size);
  }
}