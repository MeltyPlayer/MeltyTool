using System.Reflection;

using fin.io;
using fin.testing;
using fin.testing.model;

using schema.binary;

using shockwave3d.schema.w3d;

namespace shockwave3d;

public sealed class W3dModelGoldenTests
    : BModelGoldenTests<W3dModelFileBundle> {
  [Test]
  [TestCaseSource(nameof(GetGoldenDirectories_))]
  public async Task TestExportsGoldenAsExpected(
      IFileHierarchyDirectory goldenDirectory)
    => await this.AssertGolden(goldenDirectory);

  [Test]
  [TestCaseSource(nameof(GetGoldenDirectories_))]
  public async Task TestW3dSchemaRoundTrip(
      IFileHierarchyDirectory goldenDirectory) {
    var bundle = this.GetFileBundleFromDirectory(
        goldenDirectory.AssertGetExistingSubdir("input"));
    var w3d = bundle.MainFile.ReadNew<W3d>(Endianness.LittleEndian);
    await SchemaTesting.WritesAndReadsIdentically(w3d, Endianness.LittleEndian);
  }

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

