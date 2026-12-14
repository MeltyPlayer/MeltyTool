using System.Reflection;

using fin.io;
using fin.testing;

using modl.schema.modl.bw1;
using modl.schema.modl.bw1.node;

using schema.binary;

using Assert = NUnit.Framework.Assert;

namespace modl;

public sealed class Bw1ModlSchemaTests {
  private static readonly float[] EXPECTED_LOD_DISTANCES = [15f, 45f];

  [Test]
  public void TestTvetModlParsedFields() {
    var modlFile =
        GoldenAssert
            .GetRootGoldensDirectory(Assembly.GetExecutingAssembly())
            .AssertGetExistingSubdir("modl/battalion_wars_1/TVET/input")
            .GetFilesWithFileType(".modl")
            .Single();

    var modl = modlFile.ReadNew<Bw1Modl>(Endianness.BigEndian);
    Assert.Multiple(() => {
      Assert.That(modl.ExtraLodCount, Is.EqualTo(2));
      Assert.That(modl.LodSwitchDistances, Is.EqualTo(EXPECTED_LOD_DISTANCES));
      Assert.That(modl.BoundingSphere.Radius, Is.GreaterThan(1f));
      Assert.That(modl.XmemData, Has.Length.EqualTo(8));
      Assert.That(modl.Nodes, Has.Count.EqualTo(31));

      var rootNode = (Bw1Node) modl.Nodes[0];
      Assert.That(rootNode.NodeId, Is.EqualTo(0u));
      Assert.That(rootNode.Flags.UnknownBit4, Is.True);
      Assert.That(rootNode.Flags.IsLocator, Is.True);
      Assert.That(rootNode.Flags.HasEmbeddedAnim, Is.False);
      Assert.That(rootNode.Lod0MeshCount, Is.EqualTo(2));
      Assert.That(rootNode.LodSectionMeshCounts, Is.Not.Empty);
      Assert.That(rootNode.IsHidden, Is.False);

      var locatorNode = (Bw1Node) modl.Nodes[16];
      Assert.That(locatorNode.NodeId, Is.EqualTo(156u));
      Assert.That(locatorNode.Flags.IsLocator, Is.True);
      Assert.That(locatorNode.IsHidden, Is.False);

      var shadowNode = new Bw1Node(0) { NodeId = 32 };
      Assert.That(shadowNode.IsCollision, Is.False);
      Assert.That(shadowNode.IsHidden, Is.True);

      foreach (var collisionId in new uint[] { 1, 31, 150, 151 }) {
        var collisionNode = new Bw1Node(0) { NodeId = collisionId };
        Assert.That(collisionNode.IsCollision, Is.True);
        Assert.That(collisionNode.IsHidden, Is.True);
      }

      var mat0 = (Bw1Material) rootNode.Materials[0];
      Assert.That(mat0.MaterialColor, Is.EqualTo(0xFFFFFFFFu));
      Assert.That(mat0.PropertyCount, Is.EqualTo(7u));
      Assert.That(mat0.Properties[0].Key, Is.EqualTo(Bw1MaterialPropertyKey.WRAP_MODE));
      Assert.That(mat0.Properties[1].Key, Is.EqualTo(Bw1MaterialPropertyKey.WRAP_MODE));
      Assert.That(mat0.Properties[1].AsSlotValue.Slot, Is.EqualTo(1));
      Assert.That(mat0.Properties[1].AsSlotValue.Mode, Is.EqualTo(0));
    });
  }

  [Test]
  public void TestBitFieldSchemas() {
    var animFlags = new Bw1NodeAnimKeyframeFlags { RawValue = 0b10101u };
    Assert.Multiple(() => {
      Assert.That(animFlags.RotInterp0, Is.True);
      Assert.That(animFlags.PosInterp0, Is.False);
      Assert.That(animFlags.RotInterp1, Is.True);
      Assert.That(animFlags.PosInterp1, Is.False);
      Assert.That(animFlags.IsLastKeyframe, Is.True);
    });
  }
}
