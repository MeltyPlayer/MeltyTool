using System.Reflection;

using fin.io;
using fin.testing;
using fin.testing.model;

using NUnit.Framework;

using pikmin1.api;
using pikmin1.schema.anm;
using pikmin1.schema.mod;

using schema.binary;

namespace pikmin1;

public sealed class ModModelGoldenTests
    : BModelGoldenTests<ModModelFileBundle> {
  [Test]
  [TestCaseSource(nameof(GetGoldenDirectories_))]
  public async Task TestExportsGoldenAsExpected(
      IFileHierarchyDirectory goldenDirectory)
    => await this.AssertGolden(goldenDirectory);

  [Test]
  [TestCaseSource(nameof(GetGoldenDirectories_))]
  public async Task TestModSubSchemasRoundTrip(
      IFileHierarchyDirectory goldenDirectory) {
    var bundle = this.GetFileBundleFromDirectory(
        goldenDirectory.AssertGetExistingSubdir("input"));
    var mod = bundle.ModFile.ReadNew<Mod>(Endianness.BigEndian);

    await SchemaTesting.WritesAndReadsIdentically(
        mod.header,
        Endianness.BigEndian);
    await SchemaTesting.WritesAllAndReadsIdentically(
        Endianness.BigEndian,
        mod.envelopes.ToArray());
    await SchemaTesting.WritesAllAndReadsIdentically(
        Endianness.BigEndian,
        mod.vertexnbt.ToArray());
    await SchemaTesting.WritesAllAndReadsIdentically(
        Endianness.BigEndian,
        mod.vtxMatrix.ToArray());
    await SchemaTesting.WritesAllAndReadsIdentically(
        Endianness.BigEndian,
        mod.joints.ToArray());
  }

  [Test]
  [TestCaseSource(nameof(GetGoldenDirectories_))]
  public async Task TestAnmSchemaRoundTrip(
      IFileHierarchyDirectory goldenDirectory) {
    var bundle = this.GetFileBundleFromDirectory(
        goldenDirectory.AssertGetExistingSubdir("input"));
    if (bundle.AnmFile == null) {
      return;
    }

    var anm = bundle.AnmFile.ReadNew<Anm>(Endianness.BigEndian);
    await SchemaTesting.WritesAndReadsIdentically(anm, Endianness.BigEndian);
  }

  public override ModModelFileBundle GetFileBundleFromDirectory(
      IFileHierarchyDirectory directory) {
    return new ModModelFileBundle {
        ModFile = directory.FilesWithExtension(".mod").Single(),
        AnmFile = directory.FilesWithExtension(".anm").SingleOrDefault(),
    };
  }

  private static IFileHierarchyDirectory[] GetGoldenDirectories_() {
    var rootGoldenDirectory
        = GoldenAssert
            .GetRootGoldensDirectory(Assembly.GetExecutingAssembly());
    return GoldenAssert.GetGoldenDirectories(rootGoldenDirectory)
                       .ToArray();
  }
}