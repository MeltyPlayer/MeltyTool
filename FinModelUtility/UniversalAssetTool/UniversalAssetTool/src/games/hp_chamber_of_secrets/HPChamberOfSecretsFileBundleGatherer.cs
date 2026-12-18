using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using fin.io;
using fin.io.bundles;
using fin.log;
using fin.util.progress;

using hpcos.api;
using hpcos.schema.geo;

using schema.binary;

namespace uni.games.hp_chamber_of_secrets;

/// <summary>
///   Harry Potter and the Chamber of Secrets GCN file bundle gatherer
/// </summary>
// https://wiki.dolphin-emu.org/index.php?title=GHSE69
[GameIDs("GHSY69", "GHSJ13", "GHSE69", "GHSP69", "GHSX69")]
public sealed class HPChamberOfSecretsFileBundleGatherer
    : BGameCubeFileBundleGatherer {
  private static readonly ILogger LOGGER_
      = Logging.Create<HPChamberOfSecretsFileBundleGatherer>();

  private readonly record struct GeoParseResult_(
      GeoModelFileBundle? Bundle,
      List<GeoUnplacedMeshCollector.CollectedMeshEntry>? Entries,
      string? ErrorMessage);

  public override string Name => "hp_chamber_of_secrets";
  public override string Title => "Harry Potter and the Chamber of Secrets";

  protected override void GatherFileBundlesFromHierarchy(
      IFileBundleOrganizer organizer,
      IMutablePercentageProgress mutablePercentageProgress,
      IFileHierarchy fileHierarchy) {
    var geoFiles = fileHierarchy
                   .SelectMany(directory => directory.FilesWithExtension(".geo"))
                   .ToArray();
    if (geoFiles.Length == 0) {
      return;
    }

    var results = new GeoParseResult_[geoFiles.Length];
    Parallel.For(0,
                 geoFiles.Length,
                 i => {
                   var geoFile = geoFiles[i];
                   using IBinaryReader br =
                       geoFile.OpenReadAsBinary(Endianness.BigEndian);
                   if (GeoHeader.ReadVersion(br) !=
                       GeoHeader.SUPPORTED_VERSION) {
                     return;
                   }

                   GeoModelFileBundle bundle =
                       GeoModelFileBundle.Create(geoFile);
                   try {
                     var entries =
                         GeoUnplacedMeshCollector.ExtractEntries(bundle, br);
                     results[i] = new GeoParseResult_(bundle, entries, null);
                   } catch (Exception e) {
                     results[i] = new GeoParseResult_(bundle, null, e.Message);
                   }
                 });

    GeoUnplacedMeshCollector unplacedMeshes = new();
    for (var i = 0; i < results.Length; ++i) {
      var result = results[i];
      if (result.Bundle == null) {
        continue;
      }

      organizer.Add(result.Bundle);
      if (result.ErrorMessage != null) {
        LOGGER_.LogError(
            $"Failed to collect unplaced meshes from {geoFiles[i].DisplayFullPath}: {result.ErrorMessage}");
      } else if (result.Entries != null) {
        unplacedMeshes.AddEntries(result.Entries);
      }
    }

    foreach (GeoModelFileBundle bundle in unplacedMeshes.GetBundles()) {
      organizer.Add(bundle);
    }
  }
}
