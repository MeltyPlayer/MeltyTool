using schema.binary;
using schema.binary.attributes;

namespace sysdolphin.schema.melee;

/// <summary>
///   Common fighter data root ("ftLoadCommonData") from PlCo.dat.
///   Stores per-fighter part tables (+0x10) and dynamic/copy-hat bone tables
///   (+0x14), verified against SSBM main.dol (0x80067b10, 0x8007440c, 0x8007506c).
/// </summary>
public sealed class MeleeFighterCommonData
    : IDatNode, IBinaryDeserializable {
  public const int FIGHTER_KIND_COUNT = 33;

  public PlCoFighterPartInfo?[] PartInfos { get; }
    = new PlCoFighterPartInfo?[FIGHTER_KIND_COUNT];

  public PlCoDynamicBoneTable?[] DynamicBoneTables { get; }
    = new PlCoDynamicBoneTable?[FIGHTER_KIND_COUNT];

  public void Read(IBinaryReader br) {
    br.ReadUInt32s(4); // Leading common data pointers (+0x00..+0x0C)
    var partTableArrayOffset = br.ReadUInt32();        // +0x10 (-0x515c(r13))
    var dynamicBoneTableArrayOffset = br.ReadUInt32(); // +0x14 (-0x5160(r13))

    if (partTableArrayOffset != 0) {
      br.ScopedReadAt(partTableArrayOffset, () => {
        var offsets = br.ReadUInt32s(FIGHTER_KIND_COUNT);
        for (var i = 0; i < FIGHTER_KIND_COUNT; ++i) {
          if (offsets[i] != 0) {
            this.PartInfos[i] =
                br.ScopedReadAt(offsets[i], br.ReadNew<PlCoFighterPartInfo>);
          }
        }
      });
    }

    if (dynamicBoneTableArrayOffset != 0) {
      br.ScopedReadAt(dynamicBoneTableArrayOffset, () => {
        var offsets = br.ReadUInt32s(FIGHTER_KIND_COUNT);
        for (var i = 0; i < FIGHTER_KIND_COUNT; ++i) {
          if (offsets[i] != 0) {
            this.DynamicBoneTables[i] =
                br.ScopedReadAt(offsets[i],
                                br.ReadNew<PlCoDynamicBoneTable>);
          }
        }
      });
    }
  }
}

[BinarySchema]
public sealed partial class PlCoFighterPartInfo : IBinaryDeserializable {
  public const int COMMON_PART_COUNT = 54;

  public uint PartToCommonPartOffset { get; set; }
  public uint CommonPartToPartOffset { get; set; }
  private uint PartCount { get; set; }

  [RElementCount(nameof(PartCount))]
  public byte[] PartToJoint { get; set; } = [];

  [RAtPointerOrNull(nameof(CommonPartToPartOffset))]
  [ElementCount(COMMON_PART_COUNT)]
  public byte[]? CommonPartToPart { get; set; }
}

[BinarySchema]
public sealed partial class PlCoDynamicBoneTable : IBinaryDeserializable {
  public uint EntriesOffset { get; set; }
  private uint Count { get; set; }

  [RAtPointerOrNull(nameof(EntriesOffset))]
  [RElementCount(nameof(Count))]
  public PlCoDynamicBoneEntry[]? Entries { get; set; }
}

[BinarySchema]
public sealed partial class PlCoDynamicBoneEntry : IBinaryDeserializable {
  public byte PartIndex { get; set; }
  public byte ParentPartIndex { get; set; }
  public byte AttachMode { get; set; }
  public byte CopyJObjIndex { get; set; }
}
