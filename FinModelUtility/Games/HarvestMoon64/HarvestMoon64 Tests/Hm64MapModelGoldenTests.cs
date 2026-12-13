using System.Reflection;

using fin.io;
using fin.testing;
using fin.testing.model;

using hm64.api;
using hm64.schema;
using hm64.schema.mesh;
using hm64.schema.objects;

using schema.binary;
using schema.binary.testing;

namespace hm64;

public sealed class Hm64MapModelGoldenTests
    : BModelGoldenTests<Hm64MapModelFileBundle> {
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
    using var br = bundle.MainFile.OpenReadAsBinary(Endianness.BigEndian);
    var map = br.ReadNew<Map>();

    await BinarySchemaAssert.WritesAndReadsIdentically(
        map.Offsets,
        Endianness.BigEndian);
    await BinarySchemaAssert.WritesAndReadsIdentically(
        map.Grid,
        Endianness.BigEndian);
    await BinarySchemaAssert.WritesAndReadsIdentically(
        map.Objects,
        Endianness.BigEndian);

    NUnit.Framework.Assert.That(map.Mesh.TileDefinitions, NUnit.Framework.Is.Not.Empty);
    foreach (var tile in map.Mesh.TileDefinitions) {
      await BinarySchemaAssert.WritesAndReadsIdentically(
          tile,
          Endianness.BigEndian);
    }

    // Also verify direct ReadsAndWritesIdentically against raw golden slices.
    br.Position = 0;
    await BinarySchemaAssert.ReadsAndWritesIdentically<Offsets>(br);
    br.Position = map.Offsets.GridOffset;
    await BinarySchemaAssert.ReadsAndWritesIdentically<Grid>(br);
    br.Position = map.Offsets.ObjectsOffset;
    await BinarySchemaAssert.ReadsAndWritesIdentically<Objects>(br);
  }

  public override Hm64MapModelFileBundle GetFileBundleFromDirectory(
      IFileHierarchyDirectory directory)
    => new(directory.FilesWithExtension(".bin").Single());

  private static IFileHierarchyDirectory[] GetGoldenDirectories_() {
    var rootGoldenDirectory
        = GoldenAssert
            .GetRootGoldensDirectory(Assembly.GetExecutingAssembly());
    return GoldenAssert.GetGoldenDirectories(rootGoldenDirectory)
                       .ToArray();
  }
}