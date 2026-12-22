using System.Reflection;

using fin.io;
using fin.testing;
using fin.testing.model;

using gdl.api;
using gdl.schema.anim;
using gdl.schema.objects;

using schema.binary;

using Assert = NUnit.Framework.Assert;


namespace gdl;

public sealed class GauntletDarkLegacyModelGoldenTests
    : BModelGoldenTests<GauntletDarkLegacyModelFileBundle> {
  [Test]
  [TestCaseSource(nameof(GetGoldenDirectories_))]
  public async Task TestExportsGoldenAsExpected(
      IFileHierarchyDirectory goldenDirectory)
    => await this.AssertGolden(goldenDirectory);

  [Test]
  [TestCaseSource(nameof(GetGoldenDirectories_))]
  public async Task TestGdlSubSchemasRoundTrip(
      IFileHierarchyDirectory goldenDirectory) {
    var bundle = this.GetFileBundleFromDirectory(
        goldenDirectory.AssertGetExistingSubdir("input"));
    var objects = bundle.ObjectsFile.ReadNew<Objects>();
    var anim = bundle.AnimFile.ReadNew<Anim>();

    await SchemaTesting.WritesAllAndReadsIdentically(
        Endianness.LittleEndian,
        objects.Textures);
    await SchemaTesting.WritesAllAndReadsIdentically(
        Endianness.LittleEndian,
        objects.ObjectDefinitions);
    await SchemaTesting.WritesAllAndReadsIdentically(
        Endianness.LittleEndian,
        objects.TextureDefinitions);
    await SchemaTesting.WritesAllAndReadsIdentically(
        Endianness.LittleEndian,
        objects.RootObjects.SelectMany(o => o.SubObjects).ToArray());
    await SchemaTesting.WritesAllAndReadsIdentically(
        Endianness.LittleEndian,
        anim.Atrees.SelectMany(a => a.Data.ANodeInfos).ToArray());
  }

  [Test]
  [TestCaseSource(nameof(GetGoldenDirectories_))]
  public void TestAllAnimationsHavePositiveFrameCount(
      IFileHierarchyDirectory goldenDirectory) {
    var inputDirectory = goldenDirectory.AssertGetExistingSubdir("input");
    var fileBundle = this.GetFileBundleFromDirectory(inputDirectory);
    var model = new GauntletDarkLegacyModelImporter().Import(fileBundle);

    Assert.That(
        model.AnimationManager.Animations,
        Is.All.Matches<fin.model.IReadOnlyModelAnimation>(
            a => a.FrameCount >= 1));

    if (goldenDirectory.Name == "WIZ_RED90") {
      var animationNames
          = model.AnimationManager.Animations
                 .Select(a => a.Name)
                 .ToHashSet();
      foreach (var expectedName in new[] {
                   "READY",
                   "IDLE1",
                   "WALK",
                   "RUN",
                   "STRAFE_WLKF",
                   "ATTSLOW1",
                   "MAGIC",
                   "THROW1",
               }) {
        Assert.That(animationNames.Contains(expectedName),
                    Is.True,
                    expectedName);
      }

      foreach (var omittedChildName in new[] {
                   "WALK1",
                   "WALK2",
                   "RUN1",
                   "RUN2",
                   "ATTSLOW1R",
                   "MAGICS",
                   "MAGICR",
                   "THROW1S",
                   "THROW1R",
               }) {
        Assert.That(animationNames.Contains(omittedChildName),
                    Is.False,
                    omittedChildName);
      }
    } else if (goldenDirectory.Name == "CHIMERA") {
      var animationsByName
          = model.AnimationManager.Animations
                 .Where(a => a.Name != null)
                 .ToDictionary(a => a.Name!);

      foreach (var (parentName, childName) in new[] {
                   ("BITE", "BITE6"),
                   ("FIRE", "FIREBREATHE7"),
                   ("DEATH", "DEATH14"),
                   ("READY", "RDY400"),
               }) {
        Assert.That(animationsByName.ContainsKey(parentName),
                    Is.True,
                    parentName);
        Assert.That(animationsByName[parentName].MeshTracks.Count,
                    Is.GreaterThan(0),
                    parentName);
        Assert.That(animationsByName.ContainsKey(childName),
                    Is.False,
                    childName);
      }
    }
  }

  public override GauntletDarkLegacyModelFileBundle GetFileBundleFromDirectory(
      IFileHierarchyDirectory directory)
    => new() {
        ObjectsFile = directory.AssertGetExistingFile("objects.ngc"),
        TexturesFile = directory.AssertGetExistingFile("textures.ngc"),
        AnimFile = directory.AssertGetExistingFile("ANIM.PS2"),
    };

  private static IFileHierarchyDirectory[] GetGoldenDirectories_()
    => GoldenAssert
       .GetGoldenDirectories(
           GoldenAssert
               .GetRootGoldensDirectory(Assembly.GetExecutingAssembly()))
       .ToArray();
}