using fin.common;
using fin.io;
using fin.io.bundles;
using fin.util.progress;

namespace uni.games;

public abstract class BN64FileBundleGatherer : INamedFileBundleGatherer {
  public abstract string Name { get; }
  public abstract string Title { get; }
  public FileBundleGathererPlatform Platform => FileBundleGathererPlatform.N64;

  public bool IsAvailable
    => DirectoryConstants
       .ROMS_DIRECTORY
       .TryToGetExistingFileWithFileType(this.Name, out _, ".z64") ||
       ExtractorUtil.HasBeenExtracted(this.Name);

  protected virtual bool NeedsExtraction(
      ISystemDirectory extractedDir,
      ISystemDirectory cacheDir)
    => extractedDir.IsEmpty;

  protected virtual void PrepareForExtraction(
      ISystemDirectory extractedDir,
      ISystemDirectory cacheDir) {}

  protected abstract void ExtractFilesFromRom(
      IReadOnlyTreeFile romFile,
      ISystemDirectory extractedDir,
      ISystemDirectory prereqsDir);

  protected abstract void GatherFileBundlesFromHierarchy(
      IFileBundleOrganizer organizer,
      IMutablePercentageProgress mutablePercentageProgress,
      IFileHierarchy fileHierarchy);

  public void GatherFileBundles(
      IFileBundleOrganizer organizer,
      IMutablePercentageProgress mutablePercentageProgress) {
    ExtractorUtil.GetOrCreateRomDirectoriesWithPrereqsAndCache(
        this.Name,
        out var prereqsDir,
        out var cacheDir,
        out var extractedDir);

    var didExtract = false;
    if (this.NeedsExtraction(extractedDir, cacheDir)) {
      if (!DirectoryConstants
           .ROMS_DIRECTORY
           .TryToGetExistingFileWithFileType(
               this.Name,
               out var romFile,
               ".z64")) {
        return;
      }

      this.PrepareForExtraction(extractedDir, cacheDir);
      this.ExtractFilesFromRom(romFile, extractedDir, prereqsDir);
      didExtract = true;
    }

    var fileHierarchy
        = ExtractorUtil.GetFileHierarchy(this.Name, extractedDir);
    if (didExtract) {
      fileHierarchy.RefreshRootAndUpdateCache();
    }

    this.GatherFileBundlesFromHierarchy(
        organizer,
        mutablePercentageProgress,
        fileHierarchy);
  }
}