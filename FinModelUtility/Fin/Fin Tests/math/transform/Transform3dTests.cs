using System.Numerics;

using NUnit.Framework;

namespace fin.math.transform;

public sealed class Transform3dTests {
  [Test]
  public void TestChildReadsParentWorldMatrixBeforeAnyChildMutation() {
    var parent = new Transform3d {
        LocalTranslation = new Vector3(10, 20, 30),
    };

    var child = new Transform3d(parent);

    Assert.That(child.WorldMatrix, Is.EqualTo(parent.WorldMatrix));
    Assert.That(child.WorldMatrix.Translation,
                Is.EqualTo(new Vector3(10, 20, 30)));

    parent.LocalTranslation = new Vector3(-5, 4, 9);
    Assert.That(child.WorldMatrix.Translation,
                Is.EqualTo(new Vector3(-5, 4, 9)));
  }
}

