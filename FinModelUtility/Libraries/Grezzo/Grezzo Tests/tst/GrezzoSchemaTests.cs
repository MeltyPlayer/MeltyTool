using System.Reflection;

using fin.io;
using fin.testing;

using grezzo.schema.cmb;

using Assert = NUnit.Framework.Assert;
using Version = grezzo.schema.cmb.Version;

namespace grezzo;

public sealed class GrezzoSchemaTests {
  [Test]
  public void TestHashNameRoot() {
    Assert.That(GrezzoHashUtil.HashName("root"), Is.EqualTo(0x0FA2CAF0u));
  }

  [Test]
  public void TestGoldenCmbNameHashesAndQtrs() {
    var cmbDir = GoldenAssert
                 .GetRootGoldensDirectory(Assembly.GetExecutingAssembly())
                 .AssertGetExistingSubdir("cmb");

    foreach (var gameDir in GoldenAssert.GetGoldenDirectories(cmbDir)) {
      foreach (var sampleDir in gameDir.GetExistingSubdirs()) {
        var inputDir = sampleDir.AssertGetExistingSubdir("input");
        var cmbFile = inputDir.FilesWithExtension(".cmb").Single();
        var cmb = cmbFile.ReadNew<Cmb>();

        if (cmb.header.version == Version.OCARINA_OF_TIME_3D) {
          foreach (var bone in cmb.skl.bones) {
            Assert.That(bone.nameHash, Is.Null);
          }

          continue;
        }

        Assert.That(cmb.qtrs.boundingBoxes.Length, Is.GreaterThanOrEqualTo(1));
        Assert.That(
            cmb.qtrs.boundingBoxes[0].childIndices.Length,
            Is.EqualTo(4));

        if (cmb.skl.bones.Length > 0) {
          // Many CMB skeletons use "root" as bone 0, though not guaranteed.
          // Bone name hashes and mesh material hashes must stay internally consistent.
          foreach (var bone in cmb.skl.bones) {
            Assert.That(bone.nameHash, Is.Not.Null);
          }
        }

        foreach (var mesh in cmb.sklm.mshs.Meshes) {
          Assert.That(mesh.nameHash0, Is.EqualTo(mesh.nameHash1));
          if (cmb.header.version > Version.MAJORAS_MASK_3D) {
            Assert.That(
                mesh.materialNameHash,
                Is.EqualTo(cmb.mats.Materials[mesh.materialIndex].nameHash));
          }
        }
      }
    }
  }
}

