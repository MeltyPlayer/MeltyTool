using System.Reflection;

using fin.io;
using fin.testing.model;
using fin.testing;

using schema.binary;

using sysdolphin.api;
using sysdolphin.schema;

namespace sysdolphin;

public sealed class DatModelGoldenTests
    : BModelGoldenTests<DatModelFileBundle> {
  [Test]
  [TestCaseSource(nameof(GetGoldenDirectories_))]
  public async Task TestExportsGoldenAsExpected(
      IFileHierarchyDirectory goldenDirectory)
    => await this.AssertGolden(goldenDirectory);

  [Test]
  [TestCaseSource(nameof(GetGoldenDirectories_))]
  public async Task TestDatSubSchemasRoundTrip(
      IFileHierarchyDirectory goldenDirectory) {
    var bundle = this.GetFileBundleFromDirectory(
        goldenDirectory.AssertGetExistingSubdir("input"));
    var fileHeader = bundle.DatFile.ReadNew<FileHeader>(Endianness.BigEndian);
    await SchemaTesting.WritesAndReadsIdentically(
        fileHeader,
        Endianness.BigEndian);

    var dat = bundle.DatFile.ReadNew<Dat>(Endianness.BigEndian);
    var dObjs = dat.Subfiles
                   .SelectMany(s => s.JObjs)
                   .SelectMany(j => j.DObjs)
                   .ToArray();
    var peDescs = dObjs.Select(d => d.MObj?.PeDesc)
                       .Where(p => p != null)
                       .Select(p => p!)
                       .ToArray();
    await SchemaTesting.WritesAllAndReadsIdentically(
        Endianness.BigEndian,
        peDescs);

    var tObjs = dObjs.SelectMany(d => d.MObj?.TObjsAndOffsets ?? [])
                     .Select(pair => pair.Item2)
                     .ToArray();
    await SchemaTesting.WritesAllAndReadsIdentically(
        Endianness.BigEndian,
        tObjs.Select(t => t.Lod).Where(l => l != null).Select(l => l!).ToArray());
    await SchemaTesting.WritesAllAndReadsIdentically(
        Endianness.BigEndian,
        tObjs.Select(t => t.Tev).Where(t => t != null).Select(t => t!).ToArray());

    var pObjs = dObjs.SelectMany(d => d.PObjs).ToArray();
    await SchemaTesting.WritesAllAndReadsIdentically(
        Endianness.BigEndian,
        pObjs.SelectMany(p => p.Weights ?? []).SelectMany(w => w).ToArray());
  }

  public override DatModelFileBundle GetFileBundleFromDirectory(
      IFileHierarchyDirectory directory) {
    var gameName = directory.Parent.Parent.Name;
    var datFile = directory.FilesWithExtension(".dat").Single();

    return new DatModelFileBundle {
        DatFile = datFile
    };
  }

  private static IFileHierarchyDirectory[] GetGoldenDirectories_()
    => GoldenAssert
       .GetGoldenDirectories(
           GoldenAssert
               .GetRootGoldensDirectory(Assembly.GetExecutingAssembly()))
       .Where(dir => !(dir.Name is "super_smash_bros_melee"))
       .SelectMany(dir => dir.GetExistingSubdirs())
       .ToArray();
}