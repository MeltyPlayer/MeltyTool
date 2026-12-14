using System.Reflection;

using fin.io;
using fin.testing;
using fin.testing.model;

using hpcos.api;

namespace hpcos;

public sealed class GeoModelGoldenTests
    : BModelGoldenTests<GeoModelFileBundle> {
  [Test]
  [TestCaseSource(nameof(GetGoldenDirectories_))]
  public async Task TestExportsGoldenAsExpected(
      IFileHierarchyDirectory goldenDirectory)
    => await this.AssertGolden(goldenDirectory);

  public override GeoModelFileBundle GetFileBundleFromDirectory(
      IFileHierarchyDirectory directory)
    => GeoModelFileBundle.Create(
        directory.GetFilesWithFileType(".geo").Single());

  private static IFileHierarchyDirectory[] GetGoldenDirectories_()
    => GoldenAssert
       .GetGoldenDirectories(
           GoldenAssert
               .GetRootGoldensDirectory(Assembly.GetExecutingAssembly()))
       .ToArray();
}

