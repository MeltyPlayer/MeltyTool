using schema.binary;

namespace sysdolphin.schema.melee;

/// <summary>
///   Shamelessly stolen from:
///   https://github.com/Ploaj/HSDLib/blob/master/HSDRaw/Melee/Pl/SBM_PlayerModelLookupTables.cs#L5
/// </summary>
public sealed class MeleeModelLookupTables : IBinaryDeserializable {
  private const int MAX_COSTUME_ENTRIES = 12;

  public uint VisibilityLookupLength { get; private set; }
  public uint CostumeVisibilityLookupTableOffset { get; private set; }
  public uint MaterialLookupLength { get; private set; }
  public uint CostumeMaterialLookupTableOffset { get; private set; }
  public byte ItemHoldBone { get; private set; }
  public byte ShieldBone { get; private set; }
  public byte TopOfHeadBone { get; private set; }
  public byte LeftFootBone { get; private set; }
  public byte RightFootBone { get; private set; }

  public IReadOnlyList<MeleeCostumeLookupTable> CostumeVisibilityLookupTables {
    get;
    private set;
  } = [];

  public MeleeCostumeLookupTable? GetCostumeVisibilityLookupTable(
      int costumeIndex) {
    if (this.CostumeVisibilityLookupTables.Count == 0) {
      return null;
    }

    var baseEntry = this.CostumeVisibilityLookupTables[0];
    if (costumeIndex <= 0 ||
        costumeIndex >= this.CostumeVisibilityLookupTables.Count) {
      return baseEntry;
    }

    var entry = this.CostumeVisibilityLookupTables[costumeIndex];
    // Per main.dol 0x800748dc..0x8007490c, zero offsets on a costume fall back
    // to costume 0's visibility slots.
    if (entry.HighPolySlots != null && entry.LowPolySlots != null) {
      return entry;
    }

    return new MeleeCostumeLookupTable {
        HighPolyOffset =
            entry.HighPolyOffset != 0
                ? entry.HighPolyOffset
                : baseEntry.HighPolyOffset,
        LowPolyOffset =
            entry.LowPolyOffset != 0
                ? entry.LowPolyOffset
                : baseEntry.LowPolyOffset,
        MetalHighPolyOffset =
            entry.MetalHighPolyOffset != 0
                ? entry.MetalHighPolyOffset
                : baseEntry.MetalHighPolyOffset,
        MetalLowPolyOffset =
            entry.MetalLowPolyOffset != 0
                ? entry.MetalLowPolyOffset
                : baseEntry.MetalLowPolyOffset,
        HighPolySlots = entry.HighPolySlots ?? baseEntry.HighPolySlots,
        LowPolySlots = entry.LowPolySlots ?? baseEntry.LowPolySlots,
    };
  }

  public void Read(IBinaryReader br) {
    this.VisibilityLookupLength = br.ReadUInt32();
    this.CostumeVisibilityLookupTableOffset = br.ReadUInt32();
    this.MaterialLookupLength = br.ReadUInt32();
    this.CostumeMaterialLookupTableOffset = br.ReadUInt32();
    this.ItemHoldBone = br.ReadByte();
    this.ShieldBone = br.ReadByte();
    this.TopOfHeadBone = br.ReadByte();
    this.LeftFootBone = br.ReadByte();
    this.RightFootBone = br.ReadByte();

    var tables = new List<MeleeCostumeLookupTable>();
    if (this.VisibilityLookupLength > 0 &&
        this.CostumeVisibilityLookupTableOffset != 0 &&
        this.CostumeVisibilityLookupTableOffset + 16 <= br.Length) {
      var targetOffsets = new HashSet<uint>();
      var maxTableEnd =
          this.CostumeMaterialLookupTableOffset >
          this.CostumeVisibilityLookupTableOffset
              ? this.CostumeMaterialLookupTableOffset
              : br.Length;
      for (var c = 0; c < MAX_COSTUME_ENTRIES; c++) {
        var entryOffset =
            this.CostumeVisibilityLookupTableOffset + (uint) (16 * c);
        if (targetOffsets.Contains(entryOffset) ||
            entryOffset + 16 > maxTableEnd) {
          break;
        }

        uint hpOff = 0, lpOff = 0, mhpOff = 0, mlpOff = 0;
        br.ScopedReadAt(entryOffset, () => {
          hpOff = br.ReadUInt32();
          lpOff = br.ReadUInt32();
          mhpOff = br.ReadUInt32();
          mlpOff = br.ReadUInt32();
        });

        var tableByteLen = this.VisibilityLookupLength * 8;
        if ((hpOff & 3) != 0 ||
            (lpOff & 3) != 0 ||
            (mhpOff & 3) != 0 ||
            (mlpOff & 3) != 0 ||
            (hpOff != 0 && hpOff + tableByteLen > br.Length) ||
            (lpOff != 0 && lpOff + tableByteLen > br.Length) ||
            mhpOff >= br.Length ||
            mlpOff >= br.Length) {
          break;
        }

        var highPolySlots =
            TryReadLookupSlots(br, hpOff, this.VisibilityLookupLength, out var hpValid);
        var lowPolySlots =
            TryReadLookupSlots(br, lpOff, this.VisibilityLookupLength, out var lpValid);
        if (!hpValid || !lpValid) {
          break;
        }

        if (hpOff != 0) {
          targetOffsets.Add(hpOff);
        }
        if (lpOff != 0) {
          targetOffsets.Add(lpOff);
        }
        if (mhpOff != 0) {
          targetOffsets.Add(mhpOff);
        }
        if (mlpOff != 0) {
          targetOffsets.Add(mlpOff);
        }

        tables.Add(new MeleeCostumeLookupTable {
            HighPolyOffset = hpOff,
            LowPolyOffset = lpOff,
            MetalHighPolyOffset = mhpOff,
            MetalLowPolyOffset = mlpOff,
            HighPolySlots = highPolySlots,
            LowPolySlots = lowPolySlots,
        });
      }
    }

    this.CostumeVisibilityLookupTables = tables;
  }

  internal static IReadOnlyList<MeleeLookupTable>? TryReadLookupSlots(
      IBinaryReader br,
      uint offset,
      uint slotCount,
      out bool isValid) {
    isValid = true;
    if (offset == 0 || slotCount == 0) {
      return null;
    }

    if (offset + slotCount * 8 > br.Length) {
      isValid = false;
      return null;
    }

    var slots = new MeleeLookupTable[slotCount];
    var valid = true;
    br.ScopedReadAt(offset, () => {
      for (var i = 0; i < slotCount; i++) {
        var count = br.ReadUInt32();
        var entriesOffset = br.ReadUInt32();
        if (count > 64 ||
            (entriesOffset & 3) != 0 ||
            (count > 0 &&
             (entriesOffset == 0 || entriesOffset + count * 8 > br.Length))) {
          valid = false;
          return;
        }

        br.ScopedReadAt(entriesOffset, () => {
          for (var j = 0; j < count; j++) {
            var byteCount = br.ReadUInt32();
            var byteEntriesOffset = br.ReadUInt32();
            if (byteCount > 256 ||
                (byteCount > 0 &&
                 byteEntriesOffset + byteCount > br.Length)) {
              valid = false;
              return;
            }
          }
        });
        if (!valid) {
          return;
        }
      }

      br.Position = offset;
      for (var i = 0; i < slotCount; i++) {
        slots[i] = br.ReadNew<MeleeLookupTable>();
      }
    });
    isValid = valid;
    return valid ? slots : null;
  }
}