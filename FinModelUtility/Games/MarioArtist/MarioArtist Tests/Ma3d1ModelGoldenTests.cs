using System.Reflection;

using fin.io;
using fin.testing;
using fin.testing.model;

using marioartist.schema.polygon_studio;

using NUnit.Framework;

using schema.binary;

namespace marioartist;

public sealed class Ma3d1ModelGoldenTests
    : BModelGoldenTests<Ma3d1ModelFileBundle> {
  [Test]
  [TestCaseSource(nameof(GetGoldenDirectories_))]
  public async Task TestExportsGoldenAsExpected(
      IFileHierarchyDirectory goldenDirectory)
    => await this.AssertGolden(goldenDirectory);

  [Test]
  [TestCaseSource(nameof(GetGoldenDirectories_))]
  public async Task TestMa3d1SubSchemasRoundTrip(
      IFileHierarchyDirectory goldenDirectory) {
    var bundle = this.GetFileBundleFromDirectory(
        goldenDirectory.AssertGetExistingSubdir("input"));
    var ma3d1 = bundle.MainFile.ReadNew<Ma3d1>();
    await SchemaTesting.WritesAndReadsIdentically(
        ma3d1.Thumbnail,
        Endianness.BigEndian);
    await SchemaTesting.WritesAndReadsIdentically(
        ma3d1.Header,
        Endianness.BigEndian);
  }

  public override Ma3d1ModelFileBundle GetFileBundleFromDirectory(
      IFileHierarchyDirectory directory) {
    return new Ma3d1ModelFileBundle(directory.GetExistingFiles().Single());
  }

  private static IFileHierarchyDirectory[] GetGoldenDirectories_() {
    var rootGoldenDirectory
        = GoldenAssert
            .GetRootGoldensDirectory(Assembly.GetExecutingAssembly());
    return GoldenAssert
           .GetGoldenDirectories(
               rootGoldenDirectory.AssertGetExistingSubdir("ma3d1"))
           .ToArray();
  }
}