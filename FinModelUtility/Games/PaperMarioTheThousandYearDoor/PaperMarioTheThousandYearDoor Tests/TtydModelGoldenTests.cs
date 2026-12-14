using System.Reflection;

using fin.io;
using fin.testing;
using fin.testing.model;

using schema.binary;

using ttyd.api;
using ttyd.schema.model;

namespace ttyd;

public sealed class TtydModelGoldenTests
    : BModelGoldenTests<TtydModelFileBundle> {
  [Test]
  [TestCaseSource(nameof(GetGoldenDirectories_))]
  public async Task TestExportsGoldenAsExpected(
      IFileHierarchyDirectory goldenDirectory)
    => await this.AssertGolden(goldenDirectory);

  [Test]
  [TestCaseSource(nameof(GetGoldenDirectories_))]
  public async Task TestModelBlockSchemasRoundTrip(
      IFileHierarchyDirectory goldenDirectory) {
    var bundle = this.GetFileBundleFromDirectory(
        goldenDirectory.AssertGetExistingSubdir("input"));
    var model = bundle.ModelFile.ReadNew<Model>(Endianness.BigEndian);
    await SchemaTesting.WritesAndReadsIdentically(
        model.Header,
        Endianness.BigEndian,
        assertExactEndPositions: false);
    if (model.Groups.Length > 0) {
      await SchemaTesting.WritesAndReadsIdentically(
          model.Groups[0],
          Endianness.BigEndian);
    }
    if (model.Meshes.Length > 0) {
      await SchemaTesting.WritesAndReadsIdentically(
          model.Meshes[0],
          Endianness.BigEndian);
    }
    if (model.SceneGraphObjects.Length > 0) {
      await SchemaTesting.WritesAndReadsIdentically(
          model.SceneGraphObjects[0],
          Endianness.BigEndian);
    }
    if (model.Textures.Length > 0) {
      await SchemaTesting.WritesAndReadsIdentically(
          model.Textures[0],
          Endianness.BigEndian);
    }
  }

  public override TtydModelFileBundle GetFileBundleFromDirectory(
      IFileHierarchyDirectory directory)
    => new() {
        ModelFile = directory.GetExistingFiles()
                             .Single(f => !f.Name.EndsWith('-'))
    };

  private static IFileHierarchyDirectory[] GetGoldenDirectories_()
    => GoldenAssert
       .GetGoldenDirectories(
           GoldenAssert
               .GetRootGoldensDirectory(Assembly.GetExecutingAssembly()))
       .ToArray();
}