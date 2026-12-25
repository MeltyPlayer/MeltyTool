using sm64.api;

namespace sm64.schema;

public sealed class Sm64ExtractionManifest {
  public const int CURRENT_VERSION = 1;

  public int Version { get; set; } = CURRENT_VERSION;
  public ROM_Region Region { get; set; }
  public ROM_Type RomType { get; set; }
  public uint MacroPresetTableOffset { get; set; }
  public uint SpecialPresetTableOffset { get; set; }
  public uint Segment15Start { get; set; }
  public uint Segment15End { get; set; }
  public uint Segment02Start { get; set; }
  public uint Segment02End { get; set; }
}

public sealed class Sm64SegmentChunkRef {
  public byte Segment { get; set; }
  public uint RomStart { get; set; }
  public uint RomEnd { get; set; }
  public bool IsCompressed { get; set; }
  public string FilePath { get; set; } = "";
}

public sealed class Sm64LevelManifest {
  public LevelId LevelId { get; set; }
  public string Name { get; set; } = "";
  public ROM_Region Region { get; set; }
  public List<Sm64SegmentChunkRef> SegmentChunks { get; set; } = [];
}

public sealed class Sm64ModelManifest {
  public string Name { get; set; } = "";
  public byte ModelId { get; set; }
  public uint GeoOrDlSegmentedAddress { get; set; }
  public bool IsGeoLayout { get; set; }
  public bool UsesMarioAnimations { get; set; }
  public List<uint> AnimTableSegmentedAddresses { get; set; } = [];
  public List<Sm64SegmentChunkRef> SegmentChunks { get; set; } = [];
}

