using System.Numerics;

using ttyd.api;
using ttyd.schema.model.blocks;

namespace ttyd;

public sealed class TtydGroupTransformUtilsTests {
  [Test]
  public void TestZeroParentScaleUsesVectorOne() {
    var parentGroup = new Group {
        Name = "parent",
        TransformBaseIndex = 0,
        IsJoint = true,
    };
    var childGroup = new Group {
        Name = "child",
        TransformBaseIndex = 24,
        IsJoint = true,
    };

    var groupToParent = new Dictionary<Group, Group> {
        [childGroup] = parentGroup,
    };

    var transforms = new float[48];
    // Parent scale has zero X and Y (like main.dol 0x8003E3B4 check).
    transforms[3] = 0f;
    transforms[4] = 0f;
    transforms[5] = 2f;
    // Child scale = (1, 1, 1).
    transforms[24 + 3] = 1f;
    transforms[24 + 4] = 1f;
    transforms[24 + 5] = 1f;

    var childData = TtydGroupTransformUtils.GetTransformData(
        childGroup,
        groupToParent,
        transforms);

    NUnit.Framework.Assert.That(childData.JointData.UndoParentScale,
                                Is.EqualTo(Vector3.One));
  }

  [Test]
  public void TestNonZeroParentScaleInvertsPerAxis() {
    var parentGroup = new Group {
        Name = "parent",
        TransformBaseIndex = 0,
        IsJoint = true,
    };
    var childGroup = new Group {
        Name = "child",
        TransformBaseIndex = 24,
        IsJoint = true,
    };

    var groupToParent = new Dictionary<Group, Group> {
        [childGroup] = parentGroup,
    };

    var transforms = new float[48];
    transforms[3] = 2f;
    transforms[4] = 4f;
    transforms[5] = 0.5f;
    transforms[24 + 3] = 1f;
    transforms[24 + 4] = 1f;
    transforms[24 + 5] = 1f;

    var childData = TtydGroupTransformUtils.GetTransformData(
        childGroup,
        groupToParent,
        transforms);

    NUnit.Framework.Assert.That(childData.JointData.UndoParentScale,
                                Is.EqualTo(new Vector3(0.5f, 0.25f, 2f)));
  }
}

