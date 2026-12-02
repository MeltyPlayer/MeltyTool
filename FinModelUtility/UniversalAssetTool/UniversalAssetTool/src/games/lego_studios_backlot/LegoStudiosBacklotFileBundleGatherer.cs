using fin.io;
using fin.io.bundles;
using fin.util.progress;

using shockwave3d.schema.w3d;


namespace uni.games.lego_studios_backlot;

public sealed class LegoStudiosBacklotFileBundleGatherer : BPrereqsFileBundleGatherer {
  public override string Name => "lego_studios_backlot";
  public override string Title => "Lego Studios Backlot";

  public override FileBundleGathererPlatform Platform
    => FileBundleGathererPlatform.DESKTOP;

  protected override void GatherFileBundlesFromHierarchy(
      IFileBundleOrganizer organizer,
      IMutablePercentageProgress mutablePercentageProgress,
      IFileHierarchy fileHierarchy) {
    foreach (var w3dFile in fileHierarchy.Root.GetFilesWithFileType(".w3d", true)) {
      organizer.Add(new W3dModelFileBundle(w3dFile.Impl));
    }
  }
}