using schema.binary;
using schema.binary.attributes;

namespace sysdolphin.schema.melee;

/// <summary>
///   Shamelessly stolen from:
///   https://github.com/Ploaj/HSDLib/blob/master/HSDRaw/Melee/Pl/SBM_PlayerModelLookupTables.cs#L28
/// </summary>
[BinarySchema]
public sealed partial class MeleeCostumeLookupTable : IBinaryDeserializable {
  public uint HighPolyOffset { get; set; }
  public uint LowPolyOffset { get; set; }

  // TODO: Handle rest

  [RAtPointerOrNull(nameof(HighPolyOffset))]
  public MeleeLookupTable? HighPoly { get; set; }

  [RAtPointerOrNull(nameof(LowPolyOffset))]
  public MeleeLookupTable? LowPoly { get; set; }
}