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
    await SchemaTesting.WritesAllAndReadsIdentically(
        Endianness.BigEndian,
        false,
        model.Header);

    var blocks = new IBinaryConvertible?[] {
        model.Groups.FirstOrDefault(),
        model.Meshes.FirstOrDefault(),
        model.SceneGraphObjects.FirstOrDefault(),
        model.Textures.FirstOrDefault(),
    };
    await SchemaTesting.WritesAllAndReadsIdentically(
        Endianness.BigEndian,
        blocks.OfType<IBinaryConvertible>().ToArray());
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