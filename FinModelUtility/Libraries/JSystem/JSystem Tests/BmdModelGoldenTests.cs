using System.Reflection;

using fin.io;
using fin.testing;
using fin.testing.model;

using jsystem.api;
using jsystem.GCN;
using jsystem.schema.j3dgraph.bcx;

using schema.binary;

namespace jsystem;

[TestFixtureSource(nameof(GetGoldenDirectories_))]
public sealed class BmdModelGoldenTests
    : BModelGoldenTests<BmdModelFileBundle> {
  private readonly IFileHierarchyDirectory goldenDirectory_;
  private readonly BmdModelFileBundle bundle_;
  private readonly BMD bmd_;

  public BmdModelGoldenTests(
      IFileHierarchyDirectory goldenDirectory) {
    this.goldenDirectory_ = goldenDirectory;
    this.bundle_ = this.GetFileBundleFromDirectory(
        this.goldenDirectory_.AssertGetExistingSubdir("input"));
    this.bmd_ = new BMD(this.bundle_.BmdFile.ReadAllBytes());
  }

  [Test]
  public async Task TestExportsGoldenAsExpected()
    => await this.AssertGolden(this.goldenDirectory_);

  [Test]
  public async Task TestExportBmdDrw1s()
    => await SchemaTesting.WritesAndReadsIdentically(this.bmd_.DRW1);

  [Test]
  public async Task TestExportBmdEvp1s()
    => await SchemaTesting.WritesAndReadsIdentically(this.bmd_.EVP1);

  [Test]
  public async Task TestExportBmdInf1s()
    => await SchemaTesting.WritesAndReadsIdentically(this.bmd_.INF1);

  [Test]
  public async Task TestExportBmdJnt1s()
    => await SchemaTesting.WritesAndReadsIdentically(this.bmd_.JNT1);

  [Test]
  public async Task TestExportBmdMat3s()
    => await SchemaTesting.WritesAndReadsIdentically(
        this.bmd_.MAT3,
        Endianness.BigEndian);

  [Test]
  public async Task TestExportBmdShp1s()
    => await SchemaTesting.WritesAndReadsIdentically(
        this.bmd_.SHP1,
        Endianness.BigEndian);

  [Test]
  public async Task TestExportBmdVtx1s()
    => await SchemaTesting.WritesAndReadsIdentically(
        this.bmd_.VTX1,
        Endianness.BigEndian);

  [Test]
  public async Task TestExportBcxSchemas() {
    foreach (var bcxFile in this.bundle_.BcxFiles ?? []) {
      var ext = bcxFile.FileType.ToLower();
      if (ext == ".bca") {
        var bca = new Bca(bcxFile.ReadAllBytes());
        await SchemaTesting.WritesAndReadsIdentically(
            bca,
            Endianness.BigEndian);
      } else if (ext == ".bck") {
        var bck = new Bck(bcxFile.ReadAllBytes());
        await SchemaTesting.WritesAndReadsIdentically(
            bck,
            Endianness.BigEndian);
      }
    }
  }

  public override BmdModelFileBundle GetFileBundleFromDirectory(
      IFileHierarchyDirectory directory)
    => new() {
        BmdFile = directory.FilesWithExtension(".bmd").Single(),
        BcxFiles = directory.FilesWithExtensions(".bca", ".bck").ToArray(),
        BtiFiles = directory.FilesWithExtension(".bti").ToArray(),
    };

  private static IFileHierarchyDirectory[] GetGoldenDirectories_() {
    var rootGoldenDirectory
        = GoldenAssert
            .GetRootGoldensDirectory(Assembly.GetExecutingAssembly());
    return GoldenAssert.GetGoldenDirectories(rootGoldenDirectory)
                       .ToArray();
  }
}