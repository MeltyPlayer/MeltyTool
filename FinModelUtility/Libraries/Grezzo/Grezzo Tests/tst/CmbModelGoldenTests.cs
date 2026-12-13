using System.Reflection;

using fin.io;
using fin.testing;
using fin.testing.model;

using grezzo.api;
using grezzo.schema.cmb;
using grezzo.schema.csab;

using schema.binary;

namespace grezzo;

public sealed class CmbModelGoldenTests
    : BModelGoldenTests<CmbModelFileBundle> {
  [Test]
  [TestCaseSource(nameof(GetGoldenDirectories_))]
  public async Task TestExportsGoldenAsExpected(
      IFileHierarchyDirectory goldenDirectory)
    => await this.AssertGolden(goldenDirectory);

  [Test]
  [TestCaseSource(nameof(GetGoldenDirectories_))]
  public async Task TestCmbSchemaRoundTrip(
      IFileHierarchyDirectory goldenDirectory) {
    var bundle = this.GetFileBundleFromDirectory(
        goldenDirectory.AssertGetExistingSubdir("input"));
    var cmb = bundle.CmbFile.ReadNew<Cmb>();
    await SchemaTesting.WritesAndReadsIdentically(
        cmb,
        Endianness.LittleEndian,
        assertExactEndPositions: false);
  }

  [Test]
  [TestCaseSource(nameof(GetGoldenDirectories_))]
  public async Task TestCsabSchemaRoundTrip(
      IFileHierarchyDirectory goldenDirectory) {
    var bundle = this.GetFileBundleFromDirectory(
        goldenDirectory.AssertGetExistingSubdir("input"));
    foreach (var csabFile in bundle.CsabFiles ?? []) {
      var csab = csabFile.ReadNew<Csab>(Endianness.LittleEndian);
      await SchemaTesting.WritesAndReadsIdentically(
          csab,
          Endianness.LittleEndian,
          assertExactEndPositions: false);
    }
  }

  public override CmbModelFileBundle GetFileBundleFromDirectory(
      IFileHierarchyDirectory directory) {
    var cmbFile = directory.FilesWithExtension(".cmb").Single();
    return new CmbModelFileBundle(
        cmbFile,
        directory.FilesWithExtension(".csab").ToArray(),
        directory.FilesWithExtension(".ctxb").ToArray(),
        directory.FilesWithExtension(".shpa").ToArray());
  }

  private static IFileHierarchyDirectory[] GetGoldenDirectories_() {
    var rootGoldenDirectory
        = GoldenAssert
          .GetRootGoldensDirectory(Assembly.GetExecutingAssembly())
          .AssertGetExistingSubdir("cmb");
    return GoldenAssert.GetGoldenDirectories(rootGoldenDirectory)
                       .SelectMany(dir => dir.GetExistingSubdirs())
                       .ToArray();
  }
}