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

  private const int CACHE_MAGIC_ = 0x43475048; // "HPGC"
  private const int CACHE_VERSION_ = 1;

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

    Array.Sort(geoFiles,
               static (lhs, rhs)
                   => StringComparer.Ordinal.Compare(
                       lhs.LocalPath,
                       rhs.LocalPath));

    var fileStamps = GetFileLastWriteTicks_(geoFiles);

    ExtractorUtil.GetOrCreateRomDirectoriesWithCache(
        this.Name,
        out var cacheDir,
        out _);
    var cacheFile = new FinFile(Path.Join(cacheDir.FullPath, "geo_bundles.cache"));

    var results = TryLoadFromCache_(cacheFile, geoFiles, fileStamps);
    if (results == null) {
      results = ParseGeoFiles_(geoFiles);
      TrySaveToCache_(cacheFile, geoFiles, fileStamps, results);
    }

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

  private static long[] GetFileLastWriteTicks_(
      IFileHierarchyFile[] geoFiles) {
    var stamps = new long[geoFiles.Length];
    for (var i = 0; i < geoFiles.Length; ++i) {
      stamps[i] = FinFileSystem.File.GetLastWriteTimeUtc(geoFiles[i].FullPath)
                               .Ticks;
    }

    return stamps;
  }

  private static GeoParseResult_[] ParseGeoFiles_(
      IFileHierarchyFile[] geoFiles) {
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
    return results;
  }

  private static GeoParseResult_[]? TryLoadFromCache_(
      ISystemFile cacheFile,
      IFileHierarchyFile[] geoFiles,
      long[] fileLastWriteTicks) {
    if (!cacheFile.Exists) {
      return null;
    }

    try {
      using var stream = FinFileSystem.File.OpenRead(cacheFile.FullPath);
      using var br = new BinaryReader(stream);

      if (br.ReadInt32() != CACHE_MAGIC_ ||
          br.ReadInt32() != CACHE_VERSION_ ||
          br.ReadInt32() != geoFiles.Length) {
        return null;
      }

      var results = new GeoParseResult_[geoFiles.Length];
      for (var i = 0; i < geoFiles.Length; ++i) {
        var geoFile = geoFiles[i];
        var expectedTicks = fileLastWriteTicks[i];

        var cachedPath = br.ReadString();
        var cachedTicks = br.ReadInt64();
        if (cachedPath != geoFile.LocalPath ||
            cachedTicks != expectedTicks) {
          return null;
        }

        var isSupported = br.ReadBoolean();
        if (!isSupported) {
          continue;
        }

        var bundle = GeoModelFileBundle.Create(geoFile);
        var hasError = br.ReadBoolean();
        if (hasError) {
          var errorMessage = br.ReadString();
          results[i] = new GeoParseResult_(bundle, null, errorMessage);
          continue;
        }

        var entryCount = br.ReadInt32();
        var entries = new List<GeoUnplacedMeshCollector.CollectedMeshEntry>(
            entryCount);
        for (var e = 0; e < entryCount; ++e) {
          var baseName = br.ReadString();
          var meshName = br.ReadString();
          var meshOrdinal = br.ReadInt32();
          var hashLo = br.ReadUInt64();
          var hashHi = br.ReadUInt64();
          var contentHash = new UInt128(hashHi, hashLo);
          entries.Add(new GeoUnplacedMeshCollector.CollectedMeshEntry(
                          bundle,
                          baseName,
                          meshName,
                          meshOrdinal,
                          contentHash));
        }

        results[i] = new GeoParseResult_(bundle, entries, null);
      }

      return results;
    } catch {
      return null;
    }
  }

  private static void TrySaveToCache_(
      ISystemFile cacheFile,
      IFileHierarchyFile[] geoFiles,
      long[] fileLastWriteTicks,
      GeoParseResult_[] results) {
    var tempPath = $"{cacheFile.FullPath}.tmp";
    try {
      using (var stream = FinFileSystem.File.Create(tempPath))
      using (var bw = new BinaryWriter(stream)) {
        bw.Write(CACHE_MAGIC_);
        bw.Write(CACHE_VERSION_);
        bw.Write(geoFiles.Length);

        for (var i = 0; i < geoFiles.Length; ++i) {
          var geoFile = geoFiles[i];
          var ticks = fileLastWriteTicks[i];
          var result = results[i];

          bw.Write(geoFile.LocalPath);
          bw.Write(ticks);

          var isSupported = result.Bundle != null;
          bw.Write(isSupported);
          if (!isSupported) {
            continue;
          }

          var hasError = result.ErrorMessage != null;
          bw.Write(hasError);
          if (hasError) {
            bw.Write(result.ErrorMessage!);
            continue;
          }

          var entries = result.Entries;
          var entryCount = entries?.Count ?? 0;
          bw.Write(entryCount);
          for (var e = 0; e < entryCount; ++e) {
            var entry = entries![e];
            bw.Write(entry.BaseName);
            bw.Write(entry.MeshName);
            bw.Write(entry.MeshOrdinal);
            bw.Write((ulong) entry.ContentHash);
            bw.Write((ulong) (entry.ContentHash >> 64));
          }
        }
      }

      FinFileSystem.File.Move(tempPath, cacheFile.FullPath, overwrite: true);
    } catch {
      try {
        if (FinFileSystem.File.Exists(tempPath)) {
          FinFileSystem.File.Delete(tempPath);
        }
      } catch {
        // Ignore temp cleanup failures.
      }
    }
  }
}
