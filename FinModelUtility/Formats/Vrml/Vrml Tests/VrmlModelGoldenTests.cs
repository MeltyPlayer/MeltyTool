using System.Reflection;

using fin.io;
using fin.testing;
using fin.testing.model;

using vrml.api;

namespace vrml;

public sealed class VrmlModelGoldenTests
    : BModelGoldenTests<VrmlModelFileBundle> {
  [Test]
  [TestCaseSource(nameof(GetGoldenDirectories_))]
  public async Task TestExportsGoldenAsExpected(
      IFileHierarchyDirectory goldenDirectory)
    => await this.AssertGolden(goldenDirectory);

  public override VrmlModelFileBundle GetFileBundleFromDirectory(
      IFileHierarchyDirectory directory)
    => new() {
        WrlFile = directory.GetFilesWithFileType(".wrl").Single()
    };

  private static IFileHierarchyDirectory[] GetGoldenDirectories_() {
    var rootDir = GoldenAssert.GetRootGoldensDirectory(
        Assembly.GetExecutingAssembly());
    return CollectGoldenDirectories_(FileHierarchy.From(rootDir).Root)
        .ToArray();
  }

  private static IEnumerable<IFileHierarchyDirectory> CollectGoldenDirectories_(
      IFileHierarchyDirectory dir) {
    foreach (var subdir in dir.GetExistingSubdirs()) {
      if (subdir.Name.SequenceEqual("tmp")) {
        continue;
      }

      if (subdir.GetExistingSubdirs().Any(d => d.Name.SequenceEqual("input"))) {
        yield return subdir;
        continue;
      }

      foreach (var nested in CollectGoldenDirectories_(subdir)) {
        yield return nested;
      }
    }
  }
}