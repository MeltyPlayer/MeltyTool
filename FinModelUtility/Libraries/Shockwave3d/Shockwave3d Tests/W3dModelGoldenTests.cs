using System.Reflection;

using fin.io;
using fin.testing;
using fin.testing.model;

using shockwave3d.schema.w3d;

namespace shockwave3d;

public sealed class W3dModelGoldenTests
    : BModelGoldenTests<W3dModelFileBundle> {
  [Test]
  [TestCaseSource(nameof(GetGoldenDirectories_))]
  public async Task TestExportsGoldenAsExpected(
      IFileHierarchyDirectory goldenDirectory)
    => await this.AssertGolden(goldenDirectory);

  public override W3dModelFileBundle GetFileBundleFromDirectory(
      IFileHierarchyDirectory directory)
    => new(directory.GetExistingFiles()
                    .Single(f => f.FileType.Equals(
                                ".w3d",
                                StringComparison.OrdinalIgnoreCase)));

  private static IFileHierarchyDirectory[] GetGoldenDirectories_()
    => GoldenAssert
       .GetGoldenDirectories(
           GoldenAssert
               .GetRootGoldensDirectory(Assembly.GetExecutingAssembly()))
       .ToArray();
}

