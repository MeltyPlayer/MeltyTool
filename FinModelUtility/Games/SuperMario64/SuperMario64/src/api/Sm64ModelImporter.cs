using f3dzex2.image;
using f3dzex2.io;

using fin.io;
using fin.model;
using fin.model.io;
using fin.model.io.importers;
using fin.util.enumerables;

using Newtonsoft.Json;

using sm64.LevelInfo;
using sm64.memory;
using sm64.schema;
using sm64.Scripts;

namespace sm64.api;

public sealed record Sm64ModelFileBundle(
    IReadOnlyTreeFile MainFile,
    IReadOnlyTreeDirectory ExtractedRoot,
    IReadOnlyList<IReadOnlyTreeFile> AnimationFiles,
    IReadOnlyList<IReadOnlyStandaloneFile> DependencyFiles)
    : IModelFileBundle<Sm64ModelFileBundle, Sm64ModelImporter> {
  public IEnumerable<IReadOnlyStandaloneFile> Files
    => this.MainFile.Yield()
           .Concat(this.DependencyFiles)
           .Concat(this.AnimationFiles);
}

public sealed class Sm64ModelImporter
    : IModelImporter<Sm64ModelImporter, Sm64ModelFileBundle> {
  public IModel Import(Sm64ModelFileBundle fileBundle) {
    var manifest = JsonConvert.DeserializeObject<Sm64ModelManifest>(
        fileBundle.MainFile.ReadAllText())!;

    var segmentSource = new ExtractedSm64SegmentSource(
        fileBundle.ExtractedRoot,
        manifest.SegmentChunks);

    var memory = new Sm64Memory(segmentSource);
    segmentSource.LoadAllKnownSegments(memory, manifest.SegmentChunks);

    var hardware = new N64Hardware<ISm64Memory> {
        Memory = memory,
        Rsp = new Rsp(),
    };
    hardware.Rdp = new Rdp { Tmem = new NoclipTmem(hardware) };

    var files = fileBundle.Files.ToHashSet();
    var mdlLods = new Model3DLods(hardware, fileBundle, files) {
        BuildSkeletonForAnimatedParts = manifest.IsGeoLayout,
    };

    if (manifest.IsGeoLayout) {
      IoUtils.SplitSegmentedAddress(
          manifest.GeoOrDlSegmentedAddress,
          out var geoSeg,
          out var geoOff);
      mdlLods.GeoSegment = geoSeg;
      mdlLods.GeoOffset = geoOff;
      Level dummyLevel = null!;
      new GeoScriptsWrapper().parse(memory, mdlLods, ref dummyLevel, geoSeg, geoOff);
    } else {
      mdlLods.AddDl(manifest.GeoOrDlSegmentedAddress);
    }

    var highestLod = mdlLods.HighestLod2;
    var model = highestLod.Model;

    if (manifest.UsesMarioAnimations) {
      foreach (var animFile in fileBundle.AnimationFiles) {
        Sm64AnimationReader.TryImportFromM64AnimFile(
            animFile,
            mdlLods.AnimatedBones,
            model);
      }
    } else {
      foreach (var animTableAddr in manifest.AnimTableSegmentedAddresses) {
        Sm64AnimationReader.ImportFromSegmentTable(
            memory,
            animTableAddr,
            null,
            mdlLods.AnimatedBones,
            model);
      }
    }

    return model;
  }
}
