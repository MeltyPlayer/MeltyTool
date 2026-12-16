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

  private static IFileHierarchyDirectory[] GetGoldenDirectories_()
    => GoldenAssert
       .GetGoldenDirectories(
           GoldenAssert
               .GetRootGoldensDirectory(Assembly.GetExecutingAssembly()))
       .ToArray();
}