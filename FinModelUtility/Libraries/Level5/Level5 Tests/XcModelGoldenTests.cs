using System.Reflection;

using fin.io;
using fin.testing.model;
using fin.testing;

using level5.api;
using level5.schema;

using schema.binary;

namespace level5;

public sealed class XcModelGoldenTests : BModelGoldenTests<XcModelFileBundle> {
  [Test]
  [TestCaseSource(nameof(GetGoldenDirectories_))]
  public async Task TestExportsGoldenAsExpected(
      IFileHierarchyDirectory goldenDirectory)
    => await this.AssertGolden(goldenDirectory);

  [Test]
  [TestCaseSource(nameof(GetGoldenDirectories_))]
  public async Task TestMbnSchemaRoundTrip(
      IFileHierarchyDirectory goldenDirectory) {
    var bundle = this.GetFileBundleFromDirectory(
        goldenDirectory.AssertGetExistingSubdir("input"));
    foreach (var mbnFile in bundle.ModelDirectory.GetFilesWithFileType(".mbn")) {
      var mbn = mbnFile.ReadNew<Mbn>(Endianness.LittleEndian);
      await SchemaTesting.WritesAndReadsIdentically(
          mbn,
          Endianness.LittleEndian);
    }
  }

  public override XcModelFileBundle GetFileBundleFromDirectory(
      IFileHierarchyDirectory directory) {
    var modelDirectory = directory.GetExistingSubdirs()
                                  .Single(d => !d.Name.Contains('_'));
    return new XcModelFileBundle {
        ModelDirectory = modelDirectory,
        AnimationDirectories = [.. directory.GetExistingSubdirs()],
    };
  }

  private static IFileHierarchyDirectory[] GetGoldenDirectories_()
    => GoldenAssert
       .GetGoldenDirectories(
           GoldenAssert
               .GetRootGoldensDirectory(Assembly.GetExecutingAssembly())
               .AssertGetExistingSubdir("xc"))
       .ToArray();
}