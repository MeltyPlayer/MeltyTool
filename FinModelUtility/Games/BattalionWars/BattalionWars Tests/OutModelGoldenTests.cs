using System.IO.Compression;
using System.Reflection;

using fin.io;
using fin.testing;
using fin.testing.model;
using fin.util.enumerables;

using modl.api;
using modl.schema.terrain.bw1;

using schema.binary;

namespace modl;

public sealed class OutModelGoldenTests
    : BModelGoldenTests<OutModelFileBundle> {
  [Test]
  [TestCaseSource(nameof(GetGoldenDirectories_))]
  public async Task TestExportsGoldenAsExpected(
      IFileHierarchyDirectory goldenDirectory)
    => await this.AssertGolden(goldenDirectory);

  [Test]
  [TestCaseSource(nameof(GetGoldenDirectories_))]
  public async Task TestOutTerrainSchemaRoundTrip(
      IFileHierarchyDirectory goldenDirectory) {
    var bundle = this.GetFileBundleFromDirectory(
        goldenDirectory.AssertGetExistingSubdir("input"));
    Stream stream;
    if (bundle.GameVersion == GameVersion.BW2) {
      using var gz = new GZipStream(
          bundle.OutFile.OpenRead(),
          CompressionMode.Decompress);
      stream = new MemoryStream();
      gz.CopyTo(stream);
      stream.Position = 0;
    } else {
      stream = bundle.OutFile.OpenRead();
    }

    using var br = new SchemaBinaryReader(stream, Endianness.LittleEndian);
    if (bundle.GameVersion == GameVersion.BW2) {
      var terrain = br.ReadNew<Bw2Terrain>();
      await SchemaTesting.WritesAndReadsIdentically(
          terrain,
          Endianness.LittleEndian);
    } else {
      var terrain = br.ReadNew<Bw1Terrain>();
      await SchemaTesting.WritesAndReadsIdentically(
          terrain,
          Endianness.LittleEndian);
    }
  }

  public override OutModelFileBundle GetFileBundleFromDirectory(
      IFileHierarchyDirectory directory)
    => new() {
        GameVersion = directory.Parent.Parent.Name switch {
            "battalion_wars_1" => GameVersion.BW1,
            "battalion_wars_2" => GameVersion.BW2,
        },
        OutFile = directory.FilesWithExtension(".out").Single(),
        TextureDirectories = directory.Yield(),
    };

  private static IFileHierarchyDirectory[] GetGoldenDirectories_()
    => GoldenAssert
       .GetGoldenDirectories(
           GoldenAssert
               .GetRootGoldensDirectory(Assembly.GetExecutingAssembly())
               .AssertGetExistingSubdir("out"))
       .SelectMany(dir => dir.GetExistingSubdirs())
       .ToArray();
}