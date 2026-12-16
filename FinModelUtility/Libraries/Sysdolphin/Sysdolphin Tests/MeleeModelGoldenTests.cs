using System.Reflection;

using fin.io;
using fin.testing.model;
using fin.testing;

using sysdolphin.api;

namespace sysdolphin;

public sealed class MeleeModelGoldenTests
    : BModelGoldenTests<MeleeModelFileBundle> {
  [Test]
  [TestCaseSource(nameof(GetGoldenDirectories_))]
  public async Task TestExportsGoldenAsExpected(
      IFileHierarchyDirectory goldenDirectory)
    => await this.AssertGolden(goldenDirectory);

  public override MeleeModelFileBundle GetFileBundleFromDirectory(
      IFileHierarchyDirectory directory) {
    var datFiles = directory.FilesWithExtension(".dat").ToArray();
    if (datFiles.Length == 1) {
      return new MeleeModelFileBundle {
          PrimaryDatFile = datFiles.Single(),
      };
    }

    var animationDatFile =
        datFiles.Single(f => f.Name.EndsWith("AJ.dat"));
    var plCoDatFile = datFiles.SingleOrDefault(
        f => f.Name.Equals("PlCo.dat", StringComparison.OrdinalIgnoreCase));
    var kirbyCopyDatFile = datFiles.SingleOrDefault(
        f => f.NameWithoutExtension.StartsWith(
            "PlKbCp",
            StringComparison.OrdinalIgnoreCase));
    var fighterDatFile = datFiles.Single(
        f => f != animationDatFile &&
             f != plCoDatFile &&
             f != kirbyCopyDatFile &&
             f.NameWithoutExtension.Length == 4);
    var primaryDatFile = datFiles.Single(
        f => f != animationDatFile &&
             f != plCoDatFile &&
             f != kirbyCopyDatFile &&
             f != fighterDatFile);

    return new MeleeModelFileBundle {
        PrimaryDatFile = primaryDatFile,
        AnimationDatFile = animationDatFile,
        FighterDatFile = fighterDatFile,
        PlCoDatFile = plCoDatFile,
        KirbyCopyDatFile = kirbyCopyDatFile,
    };
  }

  private static IFileHierarchyDirectory[] GetGoldenDirectories_()
    => GoldenAssert
       .GetGoldenDirectories(
           GoldenAssert
               .GetRootGoldensDirectory(Assembly.GetExecutingAssembly()))
       .Where(dir => dir.Name is "super_smash_bros_melee")
       .SelectMany(dir => dir.GetExistingSubdirs())
       .ToArray();
}