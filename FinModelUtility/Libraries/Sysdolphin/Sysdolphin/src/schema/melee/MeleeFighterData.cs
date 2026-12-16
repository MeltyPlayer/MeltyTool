using schema.binary;
using schema.binary.attributes;

namespace sysdolphin.schema.melee;

/// <summary>
///   Shamelessly stolen from:
///   https://github.com/Ploaj/HSDLib/blob/master/HSDRaw/Melee/Pl/SBM_FighterData.cs
/// </summary>
[BinarySchema]
public sealed partial class MeleeFighterData : IDatNode, IBinaryDeserializable {
  public uint Attributes { get; set; }
  public uint Attributes2 { get; set; }
  public uint ModelLookupTablesOffset { get; set; }
  public uint FighterActionTableOffset { get; set; }

  public uint FighterActionDynamicBehaviorsOffset { get; set; }
  public uint DemoActionTableOffset { get; set; }
  public uint DemoActionDynamicBehaviorsOffsetO { get; set; }
  public uint ModelPartAnimationsOffset { get; set; }

  public uint ShieldPoseContainerOffset { get; set; }
  public uint IdleActionChancesOffset { get; set; }
  public uint WaitIdleActionChancesOffset { get; set; }
  public uint PhysicsOffset { get; set; }

  public uint HurtboxesOffset { get; set; }
  public uint CenterBubbleOffset { get; set; }
  public uint CoinCollisionSpheresOffset { get; set; }
  public uint CameraBoxOffset { get; set; }

  public uint ItemPickupParamsOffset { get; set; }
  public uint EnvironmentCollisionOffset { get; set; }
  public uint ArticlesOffset { get; set; }
  public uint CommonSoundEffectTableOffset { get; set; }

  public uint JostleBoxOffset { get; set; }
  public uint FighterBoneTableOffset { get; set; }

  // TODO: Handle everything else here

  [RAtPointer(nameof(ModelLookupTablesOffset))]
  public MeleeModelLookupTables ModelLookupTables { get; } = new();

  [RAtPointer(nameof(FighterBoneTableOffset))]
  public MeleeFighterBoneIds FighterBoneIds { get; } = new();

  [RAtPointerOrNull(nameof(PhysicsOffset))]
  public MeleeDynamicBehaviors? DynamicBehaviors { get; set; }

  [Ignore]
  public IReadOnlyList<MeleeFighterAction> FighterActions { get; private set; } = [];

  [Ignore]
  public IReadOnlyList<MeleeFighterAction> DemoActions { get; private set; } = [];

  // In PlGw.dat, ext_attr (ArticlesOffset 0x9ef0) + 0x28 points to an 11-slot
  // OutlineHighPoly table (0x7a10) loaded into fp->x5c8 at main.dol 0x8014a434.
  [Ignore]
  public IReadOnlyList<MeleeLookupTable>? GamewatchOutlineSlots {
    get;
    private set;
  }

  [RLogic]
  private void ReadActionTables_(IBinaryReader br) {
    var tableEnd = this.GetFighterActionTableEndOffset_((uint) br.Length);
    this.FighterActions = MeleeFighterActionTableReader.ReadFighterActions(
        br,
        this.FighterActionTableOffset,
        tableEnd);
    this.DemoActions = MeleeFighterActionTableReader.ReadDemoActions(
        br,
        this.DemoActionTableOffset);

    var visLen = this.ModelLookupTables.VisibilityLookupLength;
    if (visLen > 0 &&
        this.ArticlesOffset != 0 &&
        this.ArticlesOffset + 0x2C <= br.Length) {
      uint outlineTableOffset = 0;
      br.ScopedReadAt(this.ArticlesOffset + 0x28,
                      () => outlineTableOffset = br.ReadUInt32());
      if (outlineTableOffset != 0 && (outlineTableOffset & 3) == 0) {
        this.GamewatchOutlineSlots = MeleeModelLookupTables.TryReadLookupSlots(
            br, outlineTableOffset, visLen, out _);
      }
    }
  }

  private uint GetFighterActionTableEndOffset_(uint maxLength) {
    Span<uint> headerOffsets = [
        this.Attributes,
        this.Attributes2,
        this.ModelLookupTablesOffset,
        this.FighterActionDynamicBehaviorsOffset,
        this.DemoActionTableOffset,
        this.DemoActionDynamicBehaviorsOffsetO,
        this.ModelPartAnimationsOffset,
        this.ShieldPoseContainerOffset,
        this.IdleActionChancesOffset,
        this.WaitIdleActionChancesOffset,
        this.PhysicsOffset,
        this.HurtboxesOffset,
        this.CenterBubbleOffset,
        this.CoinCollisionSpheresOffset,
        this.CameraBoxOffset,
        this.ItemPickupParamsOffset,
        this.EnvironmentCollisionOffset,
        this.ArticlesOffset,
        this.CommonSoundEffectTableOffset,
        this.JostleBoxOffset,
        this.FighterBoneTableOffset,
    ];

    var minEnd = maxLength;
    foreach (var offset in headerOffsets) {
      if (offset > this.FighterActionTableOffset && offset < minEnd) {
        minEnd = offset;
      }
    }
    return minEnd;
  }
}