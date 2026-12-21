using schema.binary;
using schema.binary.attributes;

namespace pm.schema.fileTable.maps;

/// <summary>
///   Shamelessly stolen from:
///   https://github.com/magcius/noclip.website/blob/main/src/PaperMario64/tools/extractor.ts#L76
/// </summary>
[BinarySchema]
public sealed partial class Map : IBinaryDeserializable {
  public uint MapNameRamAddress { get; set; }
  public uint HeaderRamAddress { get; set; }
  public uint RomOverlayStartOffset { get; set; }
  public uint RomOverlayEndOffset { get; set; }
  public uint RomOverlayDestOffset { get; set; }
  public uint BackgroundNameRamAddress { get; set; }
  public uint InitCodeRamAddress { get; set; }
  public uint MapFlags { get; set; }

  [RAtPointer(nameof(MapNameRamAddress), PointerOrigin = MapTableUtil.SUBTRACT_BASE)]
  [CharCount(0x20)]
  public string MapName { get; set; }

  [RAtPointerOrNull(nameof(BackgroundNameRamAddress), PointerOrigin = MapTableUtil.SUBTRACT_BASE)]
  [CharCount(0x10)]
  public string? BackgroundName { get; set; }

  public override string ToString() => $"{this.MapName}";
}