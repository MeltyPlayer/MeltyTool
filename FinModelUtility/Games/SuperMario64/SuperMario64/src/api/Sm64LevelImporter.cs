using f3dzex2.image;

using fin.io;

using Newtonsoft.Json;

using sm64.LevelInfo;
using sm64.memory;
using sm64.schema;
using sm64.Scripts;

namespace sm64.api;

public static class Sm64LevelImporter {
  public static Level LoadLevel(Sm64LevelSceneFileBundle levelFileBundle) {
    var manifest = JsonConvert.DeserializeObject<Sm64LevelManifest>(
        levelFileBundle.MainFile.ReadAllText())!;
    var extractedRoot = levelFileBundle.ExtractedRoot;

    var commonDir = extractedRoot.AssertGetExistingSubdir("common");
    var macroBytes = commonDir.AssertGetExistingFile("macro_presets.bin").ReadAllBytes();
    var specialBytes = commonDir.AssertGetExistingFile("special_presets.bin").ReadAllBytes();
    var presetTables = Sm64PresetTables.FromBinaryBytes(macroBytes, specialBytes);

    var segmentSource = new ExtractedSm64SegmentSource(
        extractedRoot,
        manifest.SegmentChunks);

    var sm64Hardware = new N64Hardware<ISm64Memory>();
    var sm64Memory = new Sm64Memory(segmentSource);
    sm64Hardware.Memory = sm64Memory;
    sm64Hardware.Rdp = new Rdp { Tmem = new NoclipTmem(sm64Hardware) };
    sm64Hardware.Rsp = new Rsp();

    foreach (var chunk in manifest.SegmentChunks) {
      if (chunk.Segment is 0x15 or 0x02) {
        sm64Memory.TryLoadSegmentFromSource(
            chunk.Segment,
            chunk.RomStart,
            chunk.RomEnd,
            chunk.IsCompressed,
            null);
      }
    }

    var level = new Level(
        (ushort) levelFileBundle.LevelId,
        1,
        sm64Memory,
        presetTables,
        Sm64Metadata.LoadForRegion(manifest.Region));
    LevelScripts.parse(sm64Hardware, ref level, 0x15, 0);
    level.sortAndAddNoModelEntries();
    ApplyIdleAnimationsToAnimatedModels_(level);
    level.CurrentAreaID = level.Areas[0].AreaID;

    return level;
  }

  private static void ApplyIdleAnimationsToAnimatedModels_(Level level) {
    var posedModels = new HashSet<ushort>();
    foreach (var area in level.Areas) {
      var areaId = (byte?) area.AreaID;
      var objects =
          area.Objects.Concat(area.MacroObjects).Concat(area.SpecialObjects);
      foreach (var obj in objects) {
        if (posedModels.Contains(obj.ModelID) ||
            !level.ModelIDs.TryGetValue(obj.ModelID, out var model) ||
            model.AnimatedPartCount <= 0 ||
            model.GeoSegment == null) {
          continue;
        }

        if (!Sm64IdleAnimationReader.TryGetAnimationSource(
                obj,
                out var animTable,
                out var animIndex)) {
          continue;
        }

        if (!Sm64IdleAnimationReader.TryReadIdlePose(
                level.Memory,
                animTable,
                animIndex,
                areaId ?? model.GeoAreaId,
                model.AnimatedPartCount,
                out var idlePose) ||
            idlePose == null) {
          continue;
        }

        var posedModel = model.RebuildWithIdlePose(level, idlePose);
        posedModel.DefaultAnimSource = (animTable, animIndex);
        level.ModelIDs[obj.ModelID] = posedModel;
        posedModels.Add(obj.ModelID);
      }
    }
  }
}