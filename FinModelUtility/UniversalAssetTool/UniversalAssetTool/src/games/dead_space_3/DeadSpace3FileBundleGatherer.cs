using fin.io;
using fin.io.bundles;
using fin.util.progress;

using uni.platforms.desktop;

using visceral.api;

namespace uni.games.dead_space_3;

public sealed class DeadSpace3FileBundleGatherer : INamedFileBundleGatherer {
  public string Name => "dead_space_3";
  public string Title => "Dead Space 3";

  public FileBundleGathererPlatform Platform
    => FileBundleGathererPlatform.DESKTOP;

  public bool IsListed => false;
  public bool IsAvailable
    => SteamUtils.TryGetGameDirectory("Dead Space 3", out _) ||
       EaUtils.TryGetGameDirectory("Dead Space 3", out _);

  public void GatherFileBundles(
      IFileBundleOrganizer organizer,
      IMutablePercentageProgress mutablePercentageProgress) {
    ISystemDirectory deadSpace3Dir;
    if (!(SteamUtils.TryGetGameDirectory("Dead Space 3", out deadSpace3Dir) ||
          EaUtils.TryGetGameDirectory("Dead Space 3", out deadSpace3Dir))) {
      return;
    }

    ExtractorUtil.GetOrCreateRomDirectoriesWithPrereqsAndCache(
        "dead_space_3",
        out var prereqsDir,
        out var cacheDir,
        out var extractedDir);
    if (extractedDir.IsEmpty) {
      var bighExtractor = new BighExtractor();
      foreach (var vivFile in
               deadSpace3Dir.GetFilesWithFileType(".viv", true)) {
        var filelistFile = prereqsDir.AssertGetExistingFile(
            $"{vivFile.NameWithoutExtension}.filelist");

        bighExtractor.Extract(vivFile, filelistFile, extractedDir);
      }

      var strExtractor = new StrExtractor();
      foreach (var strFile in
               extractedDir.GetFilesWithFileType(".str", true)) {
        strExtractor.ExtractAndDelete(strFile, extractedDir);
      }
    }

    var assetFileHierarchy
        = ExtractorUtil.GetFileHierarchy("dead_space_3", extractedDir);
    var bnkFileIdsDictionary = new BnkFileIdsDictionary(
        extractedDir,
        new FinFile(Path.Join(cacheDir.FullPath, "bnks.ids")));
    var mtlbFileIdsDictionary = new MtlbFileIdsDictionary(
        extractedDir,
        new FinFile(Path.Join(cacheDir.FullPath, "mtlbs.ids")));
    var tg4hFileIdDictionary = new Tg4hFileIdDictionary(
        extractedDir,
        new FinFile(Path.Join(cacheDir.FullPath, "tg4hs.ids")));

    var handledGeoDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    var geoFilesByDirName =
        new Dictionary<string, IReadOnlyList<IReadOnlyTreeFile>>(
            StringComparer.OrdinalIgnoreCase);
    var geoFilesByStem =
        new Dictionary<string, IReadOnlyList<IReadOnlyTreeFile>>(
            StringComparer.OrdinalIgnoreCase);
    var orphanRcbs = new List<IReadOnlyTreeFile>();

    void AddBundle(IReadOnlyList<IReadOnlyTreeFile> geoFiles,
                   IReadOnlyTreeFile? rcbFile)
      => organizer.Add(new GeoModelFileBundle {
          GeoFiles = geoFiles,
          RcbFile = rcbFile,
          BnkFileIdsDictionary = bnkFileIdsDictionary,
          MtlbFileIdsDictionary = mtlbFileIdsDictionary,
          Tg4hFileIdDictionary = tg4hFileIdDictionary,
      });

    void RegisterGeos(string dirName, IReadOnlyList<IReadOnlyTreeFile> geoFiles) {
      geoFilesByDirName.TryAdd(dirName, geoFiles);
      foreach (var geoFile in geoFiles) {
        var stem = geoFile.NameWithoutExtension.ToString();
        geoFilesByStem.TryAdd(stem, [geoFile]);
      }
    }

    void GatherDirectory(IFileHierarchyDirectory dir) {
      var rcbFiles = GetDirectFiles(dir, "cct/export", ".rcb.win");
      var geoFileList = new List<IReadOnlyTreeFile>();

      if (dir.TryToGetExistingSubdir("rigged/export", out var riggedSubdir)) {
        handledGeoDirs.Add(riggedSubdir.FullPath);
        geoFileList.AddRange(GetDirectFiles(riggedSubdir, ".geo"));
      }

      if (dir.TryToGetExistingSubdir("export", out var exportSubdir)) {
        var exportGeos = GetDirectFiles(exportSubdir, ".geo");
        if (exportGeos.Length > 0) {
          handledGeoDirs.Add(exportSubdir.FullPath);
          geoFileList.AddRange(exportGeos);
        }
      }

      if (geoFileList.Count > 0) {
        var geoFiles = geoFileList.ToArray();
        RegisterGeos(dir.Name.ToString(), geoFiles);
        if (rcbFiles.Length <= 1) {
          AddBundle(geoFiles, rcbFiles.SingleOrDefault());
        } else {
          // Some directories (e.g. se/se_XXXX/cct/export) contain multiple .rcb.win files.
          foreach (var rcbFile in rcbFiles) {
            AddBundle(geoFiles, rcbFile);
          }
        }
      } else if (rcbFiles.Length > 0) {
        orphanRcbs.AddRange(rcbFiles);
      }

      if (!handledGeoDirs.Contains(dir.FullPath)) {
        var directGeos = GetDirectFiles(dir, ".geo");
        if (directGeos.Length > 0) {
          RegisterGeos(dir.Name.ToString(), directGeos);
          AddBundle(directGeos, null);
        }
      }

      foreach (var subdir in dir.GetExistingSubdirs()) {
        if (subdir.Name.Equals("cct", StringComparison.OrdinalIgnoreCase) ||
            subdir.Name.Equals("rigged", StringComparison.OrdinalIgnoreCase)) {
          continue;
        }

        GatherDirectory(subdir);
      }
    }

    foreach (var rootSubdir in assetFileHierarchy.Root.GetExistingSubdirs()) {
      GatherDirectory(rootSubdir);
    }

    foreach (var rcbFile in orphanRcbs) {
      var name = rcbFile.Name;
      var stem = name[..^".rcb.win".Length].ToString();
      if (geoFilesByDirName.TryGetValue(stem, out var matchedGeos) ||
          geoFilesByStem.TryGetValue(stem, out matchedGeos)) {
        AddBundle(matchedGeos, rcbFile);
      }
    }
  }

  private static IReadOnlyTreeFile[] GetDirectFiles(
      IFileHierarchyDirectory dir,
      string relativeSubdir,
      string suffix)
    => dir.TryToGetExistingSubdir(relativeSubdir, out var targetDir)
           ? GetDirectFiles(targetDir, suffix)
           : [];

  private static IReadOnlyTreeFile[] GetDirectFiles(
      IFileHierarchyDirectory dir,
      string suffix)
    => dir.GetExistingFiles()
          .Where(file => file.Name.EndsWith(suffix,
                                            StringComparison.OrdinalIgnoreCase))
          .Select(f => f.Impl)
          .ToArray();
}