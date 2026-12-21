using schema.binary;
using schema.binary.attributes;

namespace pm.schema.fileTable.maps;

/// <summary>
///   Shamelessly stolen from:
///   https://github.com/magcius/noclip.website/blob/main/src/PaperMario64/tools/extractor.ts#L64
/// </summary>
[BinarySchema]
public sealed partial class Area : IBinaryDeserializable {
  private uint MapCount { get; set; }
  public uint MapTableRamAddress { get; set; }
  public uint AreaNameRamAddress { get; set; }
  public uint AreaNameSjisRamAddress  { get; set; }

  [RAtPointer(nameof(MapTableRamAddress), PointerOrigin = MapTableUtil.SUBTRACT_BASE)]
  [RElementCount(nameof(MapCount))]
  public Map[] Maps { get; set; }

  [RAtPointer(nameof(AreaNameRamAddress), PointerOrigin = MapTableUtil.SUBTRACT_BASE)]
  [CharCount(0x10)]
  public string AreaName { get; set; }

  [RAtPointer(nameof(AreaNameSjisRamAddress), PointerOrigin = MapTableUtil.SUBTRACT_BASE)]
  [StringEncoding(TextEncoding.ShiftJis)]
  [CharCount(0x20)]
  public string AreaNameSjis { get; set; }

  public override string ToString() => $"{this.AreaName} / {this.AreaNameSjis}";
}
