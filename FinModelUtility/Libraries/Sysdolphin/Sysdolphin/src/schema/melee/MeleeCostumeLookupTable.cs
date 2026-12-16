namespace sysdolphin.schema.melee;

/// <summary>
///   Shamelessly stolen from:
///   https://github.com/Ploaj/HSDLib/blob/master/HSDRaw/Melee/Pl/SBM_PlayerModelLookupTables.cs#L28
/// </summary>
public sealed class MeleeCostumeLookupTable {
  public uint HighPolyOffset { get; init; }
  public uint LowPolyOffset { get; init; }
  public uint MetalHighPolyOffset { get; init; }
  public uint MetalLowPolyOffset { get; init; }

  public IReadOnlyList<MeleeLookupTable>? HighPolySlots { get; init; }
  public IReadOnlyList<MeleeLookupTable>? LowPolySlots { get; init; }

  public MeleeLookupTable? HighPoly => this.HighPolySlots?.FirstOrDefault();
  public MeleeLookupTable? LowPoly => this.LowPolySlots?.FirstOrDefault();
}