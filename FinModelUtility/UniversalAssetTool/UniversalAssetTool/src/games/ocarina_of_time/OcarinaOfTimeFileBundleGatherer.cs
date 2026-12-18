using f3dzex2.io;

using fin.common;
using fin.io;
using fin.io.bundles;
using fin.util.progress;

using schema.util.streams;

using UoT.api;
using UoT.memory;

namespace uni.games.ocarina_of_time;

public sealed class OcarinaOfTimeFileBundleGatherer : INamedFileBundleGatherer {
  public string Name => "ocarina_of_time";
  public string Title => "The Legend of Zelda: Ocarina of Time";

  public FileBundleGathererPlatform Platform
    => FileBundleGathererPlatform.N64;

  public bool IsAvailable
    => DirectoryConstants.ROMS_DIRECTORY.TryToGetExistingFile(
           $"{this.Name}.z64",
           out _) ||
       ExtractorUtil.HasBeenExtracted(this.Name);

  public void GatherFileBundles(
      IFileBundleOrganizer organizer,
      IMutablePercentageProgress mutablePercentageProgress) {
    if (!DirectoryConstants.ROMS_DIRECTORY.TryToGetExistingFile(
            $"{this.Name}.z64",
            out var ocarinaOfTimeRom)) {
      return;
    }

    var ocarinaOfTimeDirectory =
        ExtractorUtil.GetOrCreateExtractedDirectory("ocarina_of_time");
    var fileHierarchy
        = ExtractorUtil.GetFileHierarchy("ocarina_of_time",
                                         ocarinaOfTimeDirectory);
    var root = fileHierarchy.Root;

    var rootSysDir = root.Impl;
    var zObjectsDir = rootSysDir.GetOrCreateSubdir("zObjects");

    var zSegments = ZSegments.InitializeFromFile(ocarinaOfTimeRom);
    var objects = zSegments.Objects;
    var resolvedFiles = new IFileHierarchyFile?[objects.Count];

    {
      var n64Memory = new SlicedN64Memory(ocarinaOfTimeRom);
      var didWriteAny = false;

      for (var i = 0; i < objects.Count; ++i) {
        var zObject = objects[i];
        var path = Path.Join(zObjectsDir.Name, $"{zObject.FileName}.zobj");
        if (root.TryToGetExistingFile(path, out var existingFile)) {
          resolvedFiles[i] = existingFile;
          continue;
        }

        var zObjectFile = new FinFile(Path.Join(rootSysDir.FullPath, path));
        didWriteAny = true;
        using var fw = zObjectFile.OpenWrite();
        using var br = n64Memory.OpenSegment(zObject.SegmentChunk);
        br.CopyTo(fw);
      }

      if (didWriteAny) {
        fileHierarchy.RefreshRootAndUpdateCache();
        for (var i = 0; i < objects.Count; ++i) {
          if (resolvedFiles[i] == null) {
            var path = Path.Join(zObjectsDir.Name, $"{objects[i].FileName}.zobj");
            resolvedFiles[i] = root.AssertGetExistingFile(path);
          }
        }
      }
    }

    for (var i = 0; i < objects.Count; ++i) {
      organizer.Add(new OotModelFileBundle(
                        ocarinaOfTimeRom,
                        resolvedFiles[i]!.Impl,
                        objects[i]));
    }
  }
}