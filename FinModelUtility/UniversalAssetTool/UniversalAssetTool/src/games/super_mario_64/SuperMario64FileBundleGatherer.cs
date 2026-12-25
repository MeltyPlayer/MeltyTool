using fin.archives;
using fin.io;
using fin.io.bundles;
using fin.util.progress;

using Newtonsoft.Json;

using sm64.api;
using sm64.memory;
using sm64.schema;

namespace uni.games.super_mario_64;

public sealed class SuperMario64FileBundleGatherer : BN64FileBundleGatherer {
  public override string Name => "super_mario_64";
  public override string Title => "Super Mario 64";

  protected override bool NeedsExtraction(
      ISystemDirectory extractedDir,
      ISystemDirectory cacheDir) {
    if (!extractedDir.TryToGetExistingFile(
            "common/manifest.json",
            out var manifestFile)) {
      return true;
    }

    try {
      var manifest = JsonConvert.DeserializeObject<Sm64ExtractionManifest>(
          manifestFile.ReadAllText());
      return manifest == null ||
             manifest.Version != Sm64ExtractionManifest.CURRENT_VERSION;
    } catch {
      return true;
    }
  }

  protected override void PrepareForExtraction(
      ISystemDirectory extractedDir,
      ISystemDirectory cacheDir) {
    // Clean up legacy 0-byte extensionless level stubs so they don't linger
    // alongside populated levels/<LevelId>.json manifests.
    if (extractedDir.TryToGetExistingSubdir("levels", out var levelsDir)) {
      foreach (var file in levelsDir.GetExistingFiles()) {
        if (file.FileType == "" && new FileInfo(file.FullPath).Length == 0) {
          file.Delete();
        }
      }
    }

    if (cacheDir.TryToGetExistingFile("hierarchy.cache", out var cacheFile)) {
      cacheFile.Delete();
    }
  }

  protected override void ExtractFilesFromRom(
      IReadOnlyTreeFile romFile,
      ISystemDirectory extractedDir,
      ISystemDirectory prereqsDir)
    => new Sm64FileTableImporter().ExtractInto(
        new Sm64RomFileBundle(
            romFile,
            prereqsDir.AssertGetExistingFile("mario_animations.csv")),
        extractedDir);

  protected override void GatherFileBundlesFromHierarchy(
      IFileBundleOrganizer organizer,
      IMutablePercentageProgress mutablePercentageProgress,
      IFileHierarchy fileHierarchy) {
    var root = fileHierarchy.Root;
    var rootSysDir = root.Impl;

    var commonDir = root.AssertGetExistingSubdir("common");
    var macroPresetsFile = commonDir.AssertGetExistingFile("macro_presets.bin").Impl;
    var specialPresetsFile = commonDir.AssertGetExistingFile("special_presets.bin").Impl;

    if (root.TryToGetExistingSubdir("levels", out var levelsDir)) {
      foreach (var levelJsonFile in levelsDir.GetFilesWithFileType(".json")
                                             .OrderBy(f => f.NameWithoutExtension.ToString(),
                                                      StringComparer.Ordinal)) {
        var manifest = JsonConvert.DeserializeObject<Sm64LevelManifest>(
            levelJsonFile.ReadAllText());
        if (manifest == null) {
          continue;
        }

        var deps = new List<IReadOnlyStandaloneFile> {
            macroPresetsFile,
            specialPresetsFile,
        };
        deps.AddRange(ResolveSegmentDependencies_(rootSysDir, manifest.SegmentChunks));

        organizer.Add(new Sm64LevelSceneFileBundle(
                          levelJsonFile.Impl,
                          rootSysDir,
                          manifest.LevelId,
                          deps));
      }
    }

    IReadOnlyTreeFile[] marioAnimFiles = [];
    if (root.TryToGetExistingSubdir("animations", out var animsDir) &&
        animsDir.TryToGetExistingSubdir("mario", out var marioAnimsDir)) {
      marioAnimFiles = marioAnimsDir
                       .GetFilesWithFileType(".m64anim")
                       .OrderBy(f => f.Name.ToString(), StringComparer.Ordinal)
                       .Select(f => f.Impl)
                       .ToArray();
    }

    if (root.TryToGetExistingSubdir("models", out var modelsDir)) {
      foreach (var modelJsonFile in modelsDir.FilesWithExtensionRecursive(".json")
                                             .OrderBy(f => f.FullPath, StringComparer.Ordinal)) {
        var manifest = JsonConvert.DeserializeObject<Sm64ModelManifest>(
            modelJsonFile.ReadAllText());
        if (manifest == null) {
          continue;
        }

        var deps = ResolveSegmentDependencies_(rootSysDir, manifest.SegmentChunks);
        var anims = manifest.UsesMarioAnimations
            ? marioAnimFiles
            : Array.Empty<IReadOnlyTreeFile>();

        organizer.Add(new Sm64ModelFileBundle(
                          modelJsonFile.Impl,
                          rootSysDir,
                          anims,
                          deps));
      }
    }
  }

  private static IReadOnlyList<IReadOnlyStandaloneFile> ResolveSegmentDependencies_(
      IReadOnlyTreeDirectory extractedRoot,
      IEnumerable<Sm64SegmentChunkRef> chunks) {
    var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    var files = new List<IReadOnlyStandaloneFile>();
    foreach (var chunk in chunks) {
      if (seen.Add(chunk.FilePath)) {
        files.Add(ExtractedSm64SegmentSource.ResolveChunkFile(
                      extractedRoot,
                      chunk.FilePath));
      }
    }
    return files;
  }
}