using fin.animation;
using fin.io;
using fin.model;
using fin.model.skin;
using fin.testing;

using Assert = NUnit.Framework.Assert;

namespace ttyd.api;

public sealed class TtydModelImporterTests {
  [Test]
  public void TestSinglePoseAnimationHasOneFrameAndBakedTracks() {
    var model = ImportGoldenModel_("c_babyyoshi");
    var singlePose = model.AnimationManager.Animations.Single(
        a => a.Name == "PYS_Z_1");

    Assert.That(singlePose.FrameCount, Is.EqualTo(1));
    Assert.That(singlePose.BoneTracks, Is.Not.Empty);
  }

  [Test]
  public void TestNonZeroStartShiftsAnimationDurationToStartEndWindow() {
    var model = ImportGoldenModel_("MOBJ_RedSwitch");

    var idle = model.AnimationManager.Animations.Single(a => a.Name == "S_1");
    var active = model.AnimationManager.Animations.Single(a => a.Name == "A_1");

    Assert.That(idle.FrameCount, Is.EqualTo(119));
    Assert.That(active.FrameCount, Is.EqualTo(19));
  }

  [Test]
  public void TestParentGroupVisibilityTogglePropagatesToSubMeshes() {
    var model = ImportGoldenModel_("c_babyyoshi");
    var locator1 = model.Skin.Meshes.Single(m => m.Name == "locator1");
    Assert.That(locator1.DefaultDisplayState, Is.EqualTo(MeshDisplayState.VISIBLE));
    Assert.That(locator1.SubMeshes, Is.Not.Empty);

    var animation = model.AnimationManager.Animations.Single(
        a => a.Name == "PYS_D_3");
    var locator1Track = animation.MeshTracks.Single(t => t.Mesh == locator1);

    Assert.That(
        locator1Track.DisplayStates.TryGetAtFrameWithBinarySearch(
            6f,
            out var stateAtFrame6),
        Is.True);
    Assert.That(stateAtFrame6, Is.EqualTo(MeshDisplayState.HIDDEN));

    var visibility = new MeshVisibilityDictionary(model);
    visibility.Reset();
    Assert.That(visibility[locator1], Is.True);
    Assert.That(visibility[locator1.SubMeshes.First()], Is.True);

    visibility.SetLocalVisibility(locator1, false);
    Assert.That(visibility[locator1], Is.False);
    Assert.That(visibility[locator1.SubMeshes.First()], Is.False);
  }

  [Test]
  public void TestSteppedKeyframeHoldsValueAcrossSubframesUntilKeyTime() {
    var model = ImportGoldenModel_("c_jpiko_p");
    var animation = model.AnimationManager.Animations.Single(
        a => a.Name == "T_4");
    var scaleBone = model.Skeleton.Bones.Single(
        b => b.Name == "pPlane8_scale");
    var scaleTrack = animation.BoneTracks[scaleBone].Scales!;

    Assert.That(scaleTrack.TryGetAtFrameWithBinarySearch(2f, out var at2),
                Is.True);
    Assert.That(scaleTrack.TryGetAtFrameWithBinarySearch(2.5f, out var at2Half),
                Is.True);
    Assert.That(scaleTrack.TryGetAtFrameWithBinarySearch(3f, out var at3),
                Is.True);

    Assert.That(at2Half.Y, Is.EqualTo(at2.Y).Within(1e-4f));
    Assert.That(at3.Y, Is.EqualTo(at2.Y + 2f).Within(1e-4f));
  }

  private static IModel ImportGoldenModel_(string goldenName) {
    var rootGoldensDir = GoldenAssert.GetRootGoldensDirectory(
        typeof(TtydModelImporterTests).Assembly);
    var inputDir = rootGoldensDir.AssertGetExistingSubdir($"{goldenName}/input");
    var modelFile = inputDir.AssertGetExistingFile(goldenName);
    return new TtydModelImporter().Import(
        new TtydModelFileBundle { ModelFile = modelFile });
  }
}
