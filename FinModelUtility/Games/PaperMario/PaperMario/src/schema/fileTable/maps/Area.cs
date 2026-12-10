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

  [Ignore]
  public uint MapTableOffset
    => MapTableUtil.ConvertRamAddressToRomOffset(this.MapTableRamAddress);

  [Ignore]
  public uint AreaNameOffset
    => MapTableUtil.ConvertRamAddressToRomOffset(this.AreaNameRamAddress);

  [Ignore]
  public uint AreaNameSjisOffset
    => MapTableUtil.ConvertRamAddressToRomOffset(this.AreaNameSjisRamAddress);

  [RAtPosition(nameof(MapTableOffset))]
  [RSequenceLength(nameof(MapCount))]
  public Map[] Maps { get; set; }

  [RAtPosition(nameof(AreaNameOffset))]
  [StringLength(0x10)]
  public string AreaName { get; set; }

  [RAtPosition(nameof(AreaNameSjisOffset))]
  [StringEncoding(StringEncodingType.SHIFT_JIS)]
  [StringLength(0x20)]
  public string AreaNameSjis { get; set; }

  public override string ToString() => $"{this.AreaName} / {this.AreaNameSjis}";
}
