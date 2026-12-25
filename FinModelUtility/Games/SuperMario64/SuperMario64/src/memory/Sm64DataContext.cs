using System.Collections.ObjectModel;
using System.Globalization;

using fin.io;

using Newtonsoft.Json.Linq;

using schema.binary;

using sm64.JSON;
using sm64.schema;

namespace sm64.memory;

public static class Sm64LevelIds {
  public static IReadOnlyDictionary<string, ushort> BY_NAME { get; } =
    new ReadOnlyDictionary<string, ushort>(
        new Dictionary<string, ushort> {
            ["[C01] Bob-omb Battlefield"] = 0x09,
            ["[C02] Whomp's Fortress"] = 0x18,
            ["[C03] Jolly Roger Bay"] = 0x0C,
            ["[C04] Cool Cool Mountain"] = 0x05,
            ["[C05] Big Boo's Haunt"] = 0x04,
            ["[C06] Hazy Maze Cave"] = 0x07,
            ["[C07] Lethal Lava Land"] = 0x16,
            ["[C08] Shifting Sand Land"] = 0x08,
            ["[C09] Dire Dire Docks"] = 0x17,
            ["[C10] Snowman's Land"] = 0x0A,
            ["[C11] Wet Dry World"] = 0x0B,
            ["[C12] Tall Tall Mountain"] = 0x24,
            ["[C13] Tiny Huge Island"] = 0x0D,
            ["[C14] Tick Tock Clock"] = 0x0E,
            ["[C15] Rainbow Ride"] = 0x0F,
            ["[OW1] Castle Grounds"] = 0x10,
            ["[OW2] Inside Castle"] = 0x06,
            ["[OW3] Castle Courtyard"] = 0x1A,
            ["[BC1] Bowser Course 1"] = 0x11,
            ["[BC2] Bowser Course 2"] = 0x13,
            ["[BC3] Bowser Course 3"] = 0x15,
            ["[MCL] Metal Cap"] = 0x1C,
            ["[WCL] Wing Cap"] = 0x1D,
            ["[VCL] Vanish Cap"] = 0x12,
            ["[BB1] Bowser Battle 1"] = 0x1E,
            ["[BB2] Bowser Battle 2"] = 0x21,
            ["[BB3] Bowser Battle 3"] = 0x22,
            ["[SC1] Secret Aquarium"] = 0x14,
            ["[SC2] Rainbow Clouds"] = 0x1F,
            ["[SC3] End Cake Picture"] = 0x19,
            ["[SlC] Peach's Secret Slide"] = 0x1B,
        });

  public static IReadOnlyDictionary<ushort, string> NAME_BY_ID { get; } =
    new ReadOnlyDictionary<ushort, string>(
        BY_NAME.ToDictionary(kv => kv.Value, kv => kv.Key));
}

public sealed class Sm64Metadata {
  private static readonly Lazy<Sm64Metadata> NA_INSTANCE_ =
      new(() => LoadForRegion(ROM_Region.NORTH_AMERICA));

  public static Sm64Metadata NorthAmerica => NA_INSTANCE_.Value;

  public IReadOnlyList<BehaviorNameEntry> BehaviorNames { get; }
  public IReadOnlyDictionary<uint, BehaviorNameEntry> BehaviorByAddress { get; }
  public IReadOnlyList<ObjectComboEntry> ObjectCombos { get; }

  private Sm64Metadata(
      IReadOnlyList<BehaviorNameEntry> behaviorNames,
      IReadOnlyList<ObjectComboEntry> objectCombos) {
    this.BehaviorNames = behaviorNames;
    this.BehaviorByAddress = behaviorNames
                             .GroupBy(b => b.Behavior)
                             .ToDictionary(g => g.Key, g => g.First());
    this.ObjectCombos = objectCombos;
  }

  public BehaviorNameEntry GetBehaviorNameEntry(uint address)
    => this.BehaviorByAddress.TryGetValue(address, out var entry)
        ? entry
        : new BehaviorNameEntry("Undefined Behavior", address);

  public string? TryFindObjectName(
      byte modelId,
      uint modelAddress,
      uint behaviorAddress = 0) {
    ObjectComboEntry? byModelAndAddress = null;
    ObjectComboEntry? byModelOnly = null;

    foreach (var combo in this.ObjectCombos) {
      if (combo.ModelID != modelId) {
        continue;
      }

      if (modelAddress != 0 &&
          combo.ModelSegmentAddress == modelAddress &&
          behaviorAddress != 0 &&
          combo.Behavior == behaviorAddress) {
        return combo.Name;
      }

      if (modelAddress != 0 && combo.ModelSegmentAddress == modelAddress) {
        byModelAndAddress ??= combo;
      }

      byModelOnly ??= combo;
    }

    if (byModelAndAddress != null) {
      return byModelAndAddress.Name;
    }

    if (byModelOnly != null) {
      return byModelOnly.Name;
    }

    if (behaviorAddress != 0 &&
        this.BehaviorByAddress.TryGetValue(behaviorAddress, out var beh)) {
      return beh.Name;
    }

    return null;
  }

  public static Sm64Metadata LoadForRegion(ROM_Region region) {
    var behaviorNames = ParseBehaviorNames_(ResolveDataPath_("BehaviorNames.json"));
    var behaviorByAddress = behaviorNames
                            .GroupBy(b => b.Behavior)
                            .ToDictionary(g => g.Key, g => g.First());

    var combosFileName = region switch {
        ROM_Region.NORTH_AMERICA => "ObjectCombos_NA.json",
        ROM_Region.EUROPE        => "ObjectCombos_EU.json",
        ROM_Region.JAPAN         => "ObjectCombos_JP.json",
        ROM_Region.JAPAN_SHINDOU => "ObjectCombos_JS.json",
        ROM_Region.CHINESE_IQUE  => "ObjectCombos_IQ.json",
        _                        => "ObjectCombos_NA.json",
    };
    var objectCombos = ParseObjectCombos_(
        ResolveDataPath_(combosFileName),
        behaviorByAddress);

    return new Sm64Metadata(behaviorNames, objectCombos);
  }

  private static string ResolveDataPath_(string fileName) {
    var appRelative = Path.Join(AppContext.BaseDirectory, "data", fileName);
    if (File.Exists(appRelative)) {
      return appRelative;
    }

    var assemblyRelative = Path.Join(
        Path.GetDirectoryName(typeof(Sm64Metadata).Assembly.Location) ?? "",
        "data",
        fileName);
    if (File.Exists(assemblyRelative)) {
      return assemblyRelative;
    }

    return Path.Join(".", "data", fileName);
  }

  private static List<BehaviorNameEntry> ParseBehaviorNames_(string filename) {
    var entries = new List<BehaviorNameEntry>();
    if (!File.Exists(filename)) {
      return entries;
    }

    var o = JObject.Parse(File.ReadAllText(filename));
    if (o["BehaviorNames"] is not JArray array) {
      return entries;
    }

    foreach (var token in array.Children()) {
      if (token is not JObject entry ||
          entry["Name"] == null ||
          entry["Behavior"] == null) {
        continue;
      }

      var name = entry["Name"]!.ToString();
      var behavior = ParseUInt_(entry["Behavior"]!.ToString());
      entries.Add(new BehaviorNameEntry(name, behavior));
    }

    return entries;
  }

  private static List<ObjectComboEntry> ParseObjectCombos_(
      string filename,
      IReadOnlyDictionary<uint, BehaviorNameEntry> behaviorByAddress) {
    var entries = new List<ObjectComboEntry>();
    if (!File.Exists(filename)) {
      return entries;
    }

    var o = JObject.Parse(File.ReadAllText(filename));
    if (o["ObjectCombos"] is not JArray array) {
      return entries;
    }

    foreach (var token in array.Children()) {
      if (token is not JObject entry ||
          entry["Name"] == null ||
          entry["ModelID"] == null ||
          entry["ModelAddress"] == null ||
          entry["Behavior"] == null) {
        continue;
      }

      var name = entry["Name"]!.ToString();
      var modelId = ParseByte_(entry["ModelID"]!.ToString());
      var modelAddress = ParseUInt_(entry["ModelAddress"]!.ToString());
      var behavior = ParseUInt_(entry["Behavior"]!.ToString());
      var behaviorName = behaviorByAddress.TryGetValue(behavior, out var bne)
          ? bne.Name
          : "Undefined Behavior";

      var oce = new ObjectComboEntry(
          name,
          modelId,
          modelAddress,
          behavior,
          behaviorName);
      if (entry["BP1_NAME"] != null) oce.BP1_NAME = entry["BP1_NAME"]!.ToString();
      if (entry["BP2_NAME"] != null) oce.BP2_NAME = entry["BP2_NAME"]!.ToString();
      if (entry["BP3_NAME"] != null) oce.BP3_NAME = entry["BP3_NAME"]!.ToString();
      if (entry["BP4_NAME"] != null) oce.BP4_NAME = entry["BP4_NAME"]!.ToString();
      if (entry["BP1_DESCRIPTION"] != null) oce.BP1_DESCRIPTION = entry["BP1_DESCRIPTION"]!.ToString();
      if (entry["BP2_DESCRIPTION"] != null) oce.BP2_DESCRIPTION = entry["BP2_DESCRIPTION"]!.ToString();
      if (entry["BP3_DESCRIPTION"] != null) oce.BP3_DESCRIPTION = entry["BP3_DESCRIPTION"]!.ToString();
      if (entry["BP4_DESCRIPTION"] != null) oce.BP4_DESCRIPTION = entry["BP4_DESCRIPTION"]!.ToString();
      entries.Add(oce);
    }

    return entries;
  }

  private static byte ParseByte_(string str) {
    if (str.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) {
      return byte.Parse(str.AsSpan(2), NumberStyles.HexNumber);
    }

    if (str.StartsWith('$')) {
      return byte.Parse(str.AsSpan(1), NumberStyles.HexNumber);
    }

    return byte.Parse(str);
  }

  private static uint ParseUInt_(string str) {
    if (str.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) {
      return uint.Parse(str.AsSpan(2), NumberStyles.HexNumber);
    }

    if (str.StartsWith('$')) {
      return uint.Parse(str.AsSpan(1), NumberStyles.HexNumber);
    }

    return uint.Parse(str);
  }
}

public sealed class Sm64PresetTables {
  public const int MACRO_PRESET_COUNT = 366;
  public const int PRESET_ENTRY_BYTES = 8;

  public IReadOnlyList<PresetMacroEntry> MacroPresets { get; }
  public IReadOnlyDictionary<byte, byte[]> SpecialPresetsById { get; }
  public byte[] MacroPresetBytes { get; }
  public byte[] SpecialPresetBytes { get; }

  private Sm64PresetTables(byte[] macroBytes, byte[] specialBytes) {
    this.MacroPresetBytes = macroBytes;
    this.SpecialPresetBytes = specialBytes;

    var macroList = new List<PresetMacroEntry>(MACRO_PRESET_COUNT);
    using (var br = new SchemaBinaryReader(macroBytes)) {
      ushort presetId = 0x1F;
      var count = Math.Min(MACRO_PRESET_COUNT,
                           macroBytes.Length / PRESET_ENTRY_BYTES);
      for (var i = 0; i < count; ++i) {
        var entry = br.ReadNew<PresetMacroEntry>();
        entry.PresetId = presetId++;
        macroList.Add(entry);
      }
    }
    this.MacroPresets = macroList;

    var specialDict = new Dictionary<byte, byte[]>();
    for (var offset = 0;
         offset + PRESET_ENTRY_BYTES <= specialBytes.Length;
         offset += PRESET_ENTRY_BYTES) {
      var id = specialBytes[offset];
      if (id == 0xFF) {
        break;
      }

      specialDict[id] = specialBytes.AsSpan(offset, PRESET_ENTRY_BYTES).ToArray();
    }
    this.SpecialPresetsById = specialDict;
  }

  public byte[] GetSpecialObjectEntry(byte presetId)
    => this.SpecialPresetsById.TryGetValue(presetId, out var entry)
        ? entry
        : new byte[PRESET_ENTRY_BYTES];

  public byte[] GetMacroObjectEntryBytes(uint presetId) {
    var tableOffset = (int) ((presetId - 0x1F) * PRESET_ENTRY_BYTES);
    var data = new byte[PRESET_ENTRY_BYTES];
    if (tableOffset >= 0 &&
        tableOffset + PRESET_ENTRY_BYTES <= this.MacroPresetBytes.Length) {
      Array.Copy(this.MacroPresetBytes, tableOffset, data, 0, PRESET_ENTRY_BYTES);
    }
    return data;
  }

  public static Sm64PresetTables FromBinaryBytes(
      byte[] macroBytes,
      byte[] specialBytes)
    => new(macroBytes, specialBytes);

  public static Sm64PresetTables FromRomBytes(
      byte[] romBytes,
      MemoryConstants constants) {
    var macroLen = Math.Min(
        MACRO_PRESET_COUNT * PRESET_ENTRY_BYTES,
        Math.Max(0, romBytes.Length - (int) constants.MacroPresetTable));
    var macroBytes = new byte[macroLen];
    Array.Copy(romBytes, (int) constants.MacroPresetTable, macroBytes, 0, macroLen);

    var specialStart = (int) constants.SpecialPresetTable;
    var specialLen = 0;
    while (specialStart + specialLen + PRESET_ENTRY_BYTES <= romBytes.Length) {
      var id = romBytes[specialStart + specialLen];
      specialLen += PRESET_ENTRY_BYTES;
      if (id == 0xFF) {
        break;
      }
    }

    var specialBytes = new byte[specialLen];
    Array.Copy(romBytes, specialStart, specialBytes, 0, specialLen);
    return new(macroBytes, specialBytes);
  }
}

