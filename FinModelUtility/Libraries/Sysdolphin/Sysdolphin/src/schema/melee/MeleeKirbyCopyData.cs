using schema.binary;

namespace sysdolphin.schema.melee;

/// <summary>
///   Visibility lookup tables for Kirby's copy-ability hat files (PlKbCp*.dat,
///   root node ftDataKirbyCopy*), matching ftKb_Init / ftKb_SpecialHi in main.dol.
/// </summary>
public sealed class MeleeKirbyCopyData : IDatNode, IBinaryDeserializable {
  public MeleeLookupTable? HighPoly { get; private set; }
  public MeleeLookupTable? LowPoly { get; private set; }
  public MeleeLookupTable? Metal { get; private set; }

  public void Read(IBinaryReader br) {
    var w0 = br.ReadUInt32();
    var w1 = br.ReadUInt32();
    var w2 = br.ReadUInt32();

    // PlKbCp{Dk,Fc,Gw,Mt,Pr}.dat place the visibility length at +0x00 and the
    // table pointer array at +0x04; the other 20 copy files place them at +0x04/+0x08.
    uint visPtrsOffset;
    if (w0 is > 0 and < 0x10 && w1 != 0) {
      visPtrsOffset = w1;
    } else if (w1 is > 0 and < 0x10 && w2 != 0) {
      visPtrsOffset = w2;
    } else {
      return;
    }

    if (visPtrsOffset + 12 > br.Length) {
      return;
    }

    br.ScopedReadAt(visPtrsOffset, () => {
      var highPolyOffset = br.ReadUInt32();
      var lowPolyOffset = br.ReadUInt32();
      var metalOffset = br.ReadUInt32();

      this.HighPoly = ReadLookupTableOrNull_(br, highPolyOffset);
      this.LowPoly = ReadLookupTableOrNull_(br, lowPolyOffset);
      this.Metal = ReadLookupTableOrNull_(br, metalOffset);
    });
  }

  private static MeleeLookupTable? ReadLookupTableOrNull_(
      IBinaryReader br,
      uint offset) {
    if (offset == 0 || offset + 8 > br.Length) {
      return null;
    }

    MeleeLookupTable? table = null;
    br.ScopedReadAt(offset, () => table = br.ReadNew<MeleeLookupTable>());
    return table;
  }
}

