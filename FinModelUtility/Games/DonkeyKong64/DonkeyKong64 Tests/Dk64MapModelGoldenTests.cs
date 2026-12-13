using System.Reflection;

using fin.io;
using fin.testing;
using fin.testing.model;

using dk64.api;
using dk64.schema.map;

using schema.binary;
using schema.binary.testing;

namespace dk64;

public sealed class Dk64MapModelGoldenTests
    : BModelGoldenTests<Dk64MapModelFileBundle> {
  [Test]
  [TestCaseSource(nameof(GetGoldenDirectories_))]
  public async Task TestExportsGoldenAsExpected(
      IFileHierarchyDirectory goldenDirectory)
    => await this.AssertGolden(goldenDirectory);

  [Test]
  [TestCaseSource(nameof(GetGoldenDirectories_))]
  public async Task TestSchemaRoundTrip(
      IFileHierarchyDirectory goldenDirectory) {
    var bundle = this.GetFileBundleFromDirectory(
        goldenDirectory.AssertGetExistingSubdir("input"));
    using var br = bundle.MapFile.OpenReadAsBinary(Endianness.BigEndian);
    var map = br.ReadNew<Map>();

    NUnit.Framework.Assert.That(map.MapChunks, NUnit.Framework.Is.Not.Empty);
    NUnit.Framework.Assert.That(map.MapSections, NUnit.Framework.Is.Not.Empty);

    await BinarySchemaAssert.WritesAndReadsIdentically(
        map.MapChunks[0],
        Endianness.BigEndian);
    await BinarySchemaAssert.WritesAndReadsIdentically(
        map.MapSections[0],
        Endianness.BigEndian);
  }

  public override Dk64MapModelFileBundle GetFileBundleFromDirectory(
      IFileHierarchyDirectory directory)
    => new(directory.GetExistingFiles().Single(f => f.Name.StartsWith("map")),
           directory);

  private static IFileHierarchyDirectory[] GetGoldenDirectories_() {
    var rootGoldenDirectory
        = GoldenAssert
            .GetRootGoldensDirectory(Assembly.GetExecutingAssembly());
    return GoldenAssert.GetGoldenDirectories(rootGoldenDirectory)
                       .ToArray();
  }
}