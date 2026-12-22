using System.Reflection;

using fin.io;
using fin.testing;
using fin.testing.model;

using marioartist.api;
using marioartist.schema.talent_studio;

using NUnit.Framework;

using schema.binary;

namespace marioartist;

public sealed class TstltModelGoldenTests
    : BModelGoldenTests<TstltModelFileBundle> {
  [Test]
  [TestCaseSource(nameof(GetGoldenDirectories_))]
  public async Task TestExportsGoldenAsExpected(
      IFileHierarchyDirectory goldenDirectory)
    => await this.AssertGolden(goldenDirectory);

  [Test]
  [TestCaseSource(nameof(GetGoldenDirectories_))]
  public async Task TestTstltSubSchemasRoundTrip(
      IFileHierarchyDirectory goldenDirectory) {
    var bundle = this.GetFileBundleFromDirectory(
        goldenDirectory.AssertGetExistingSubdir("input"));
    var tstlt = bundle.MainFile.ReadNew<Tstlt>();
    await SchemaTesting.WritesAndReadsIdentically(
        tstlt.Thumbnail,
        Endianness.BigEndian);

    TstltModelImporter.Import(bundle, out _, out var expressions);
    await SchemaTesting.WritesAllAndReadsIdentically(
        Endianness.BigEndian,
        expressions);
  }

  public override TstltModelFileBundle GetFileBundleFromDirectory(
      IFileHierarchyDirectory directory) {
    return new TstltModelFileBundle(directory.GetExistingFiles().Single());
  }

  private static IFileHierarchyDirectory[] GetGoldenDirectories_() {
    var rootGoldenDirectory
        = GoldenAssert
            .GetRootGoldensDirectory(Assembly.GetExecutingAssembly());
    return GoldenAssert
           .GetGoldenDirectories(
               rootGoldenDirectory.AssertGetExistingSubdir("tstlt"))
           .ToArray();
  }
}