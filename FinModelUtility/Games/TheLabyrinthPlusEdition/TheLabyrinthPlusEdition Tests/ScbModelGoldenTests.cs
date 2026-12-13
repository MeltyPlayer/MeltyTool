using System.Reflection;

using fin.io;
using fin.testing.model;
using fin.testing;

using schema.binary;

using tlpe.api;
using tlpe.scb;


namespace tlpe;

public sealed class ScbModelGoldenTests
    : BModelGoldenTests<ScbModelFileBundle> {
  [Test]
  [TestCaseSource(nameof(GetGoldenDirectories_))]
  public async Task TestExportsGoldenAsExpected(
      IFileHierarchyDirectory goldenDirectory)
    => await this.AssertGolden(goldenDirectory);

  [Test]
  [TestCaseSource(nameof(GetGoldenDirectories_))]
  public async Task TestScbSchemaRoundTrip(
      IFileHierarchyDirectory goldenDirectory) {
    var bundle = this.GetFileBundleFromDirectory(
        goldenDirectory.AssertGetExistingSubdir("input"));
    using var br = bundle.ScbFile.OpenReadAsBinary(Endianness.LittleEndian);
    await SchemaTesting.ReadsAndWritesIdentically<Scb>(br);
  }

  public override ScbModelFileBundle GetFileBundleFromDirectory(
      IFileHierarchyDirectory directory)
    => new(directory.GetFilesWithFileType(".scb").Single(),
           directory.AssertGetExistingFile("Balls.gam"),
           directory);

  private static IFileHierarchyDirectory[] GetGoldenDirectories_()
    => GoldenAssert
       .GetGoldenDirectories(
           GoldenAssert
               .GetRootGoldensDirectory(Assembly.GetExecutingAssembly()))
       .ToArray();
}