using System.Numerics;

using fin.animation.keyframes;
using fin.model.impl;

using NUnit.Framework;

using Assert = NUnit.Framework.Assert;

namespace fin.model.util;

public sealed class DefaultAnimationSelectorTests {
  [Test]
  public void TestKeepsFirstAnimationWhenValidAndInBounds() {
    var model = ModelImpl.CreateForViewer();
    var bone = model.Skeleton.Root.AddChild(0, 0, 0);

    var a0 = model.AnimationManager.AddAnimation();
    a0.Name = "walk";
    a0.FrameCount = 30;
    a0.GetOrCreateBoneTracks(bone).UseCombinedTranslationKeyframes()
      .SetKeyframe(0, new Vector3(0, 0.5f, 0));

    var a1 = model.AnimationManager.AddAnimation();
    a1.Name = "idle";
    a1.FrameCount = 30;

    Assert.That(DefaultAnimationSelector.SelectDefaultAnimation(model),
                Is.SameAs(a0));
  }

  [Test]
  public void TestSkipsFarCutsceneAndBrokenAnimations() {
    var model = ModelImpl.CreateForViewer();
    var bone = model.Skeleton.Root.AddChild(0, 0, 0);

    var broken = model.AnimationManager.AddAnimation();
    broken.Name = "* broken_anim";
    broken.FrameCount = 0;

    var cutscene = model.AnimationManager.AddAnimation();
    cutscene.Name = "npcfcivilian_se_0321_010";
    cutscene.FrameCount = 82;
    cutscene.GetOrCreateBoneTracks(bone).UseCombinedTranslationKeyframes()
          .SetKeyframe(0, new Vector3(-4.7f, -2.8f, -81.8f));

    var walk = model.AnimationManager.AddAnimation();
    walk.Name = "npcf_walk";
    walk.FrameCount = 64;
    walk.GetOrCreateBoneTracks(bone).UseCombinedTranslationKeyframes()
        .SetKeyframe(0, new Vector3(0, 0.9f, 0));

    var idle = model.AnimationManager.AddAnimation();
    idle.Name = "npcf_idle";
    idle.FrameCount = 30;

    Assert.That(DefaultAnimationSelector.SelectDefaultAnimation(model),
                Is.SameAs(idle));
  }

  [Test]
  public void TestSkipsZeroScaleAnimationWhenVisibleExists() {
    var model = ModelImpl.CreateForViewer();
    var bone = model.Skeleton.Root.AddChild(0, 0, 0);

    var hidden = model.AnimationManager.AddAnimation();
    hidden.Name = "helmet_open_idle";
    hidden.FrameCount = 1;
    hidden.GetOrCreateBoneTracks(bone).UseCombinedScaleKeyframes()
          .SetKeyframe(0, Vector3.Zero);

    var visible = model.AnimationManager.AddAnimation();
    visible.Name = "helmet_close";
    visible.FrameCount = 30;
    visible.GetOrCreateBoneTracks(bone).UseCombinedScaleKeyframes()
           .SetKeyframe(0, Vector3.One);

    Assert.That(DefaultAnimationSelector.SelectDefaultAnimation(model),
                Is.SameAs(visible));
  }
}

