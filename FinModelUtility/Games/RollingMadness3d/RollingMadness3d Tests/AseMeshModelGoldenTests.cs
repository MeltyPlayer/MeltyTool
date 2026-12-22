using System.Reflection;

using fin.io;
using fin.testing;
using fin.testing.model;

using rollingMadness.api;
using rollingMadness.schema;

using schema.binary;

namespace rollingMadness;

public sealed class AseMeshModelGoldenTests
    : BModelGoldenTests<AseMeshModelFileBundle> {
  [Test]
  [TestCaseSource(nameof(GetGoldenDirectories_))]
  public async Task TestExportsGoldenAsExpected(
      IFileHierarchyDirectory goldenDirectory)
    => await this.AssertGolden(goldenDirectory);

  [Test]
  [TestCaseSource(nameof(GetGoldenDirectories_))]
  public async Task TestAseMeshSchemaRoundTrip(
      IFileHierarchyDirectory goldenDirectory) {
    var bundle = this.GetFileBundleFromDirectory(
        goldenDirectory.AssertGetExistingSubdir("input"));
    var aseMesh = bundle.AseMeshFile.ReadNew<AseMesh>();
    await SchemaTesting.WritesAndReadsIdentically(aseMesh);
  }

  public override AseMeshModelFileBundle GetFileBundleFromDirectory(
      IFileHierarchyDirectory directory)
    => new(directory.FilesWithExtension(".ase.mesh").Single(), directory);

  private static IFileHierarchyDirectory[] GetGoldenDirectories_()
    => GoldenAssert
       .GetGoldenDirectories(
           GoldenAssert
               .GetRootGoldensDirectory(Assembly.GetExecutingAssembly()))
       .ToArray();
}