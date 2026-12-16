using ttyd.schema.model.blocks;

using Assert = NUnit.Framework.Assert;

namespace ttyd.api;

public sealed class TtydGroupTransformKeyframesTests {
  [Test]
  public void TestSinglePoseEvaluatesKeyframeZero() {
    var keyframes = new TtydGroupTransformKeyframes(
        [1f, 2f, 3f],
        animationLength: 1,
        loop: false,
        animationDuration: 0f);
    keyframes.AddDeltasForKeyframe(
        0f,
        [
            new GroupTransformDelta {
                IndexDelta = 1,
                ValueDelta = 80,
            },
        ]);

    var baked = keyframes.BakeTransformsAtFrames();
    Span<float> frame0 = stackalloc float[3];
    baked.GetTransformsAtFrame(new Group { TransformBaseIndex = 0 }, 0, frame0);

    Assert.That(frame0[0], Is.EqualTo(1f));
    Assert.That(frame0[1], Is.EqualTo(7f));
    Assert.That(frame0[2], Is.EqualTo(3f));
  }

  [Test]
  public void TestSinglePoseWithMultipleKeyframesAtZeroClampsDuration() {
    var keyframes = new TtydGroupTransformKeyframes(
        [0f, 0f],
        animationLength: 1,
        loop: false,
        animationDuration: 0f);
    keyframes.AddDeltasForKeyframe(
        0f,
        [
            new GroupTransformDelta {
                IndexDelta = 0,
                ValueDelta = 16,
            },
        ]);
    keyframes.AddDeltasForKeyframe(
        0f,
        [
            new GroupTransformDelta {
                IndexDelta = 1,
                ValueDelta = 32,
            },
        ]);

    var baked = keyframes.BakeTransformsAtFrames();
    Span<float> frame0 = stackalloc float[2];
    baked.GetTransformsAtFrame(new Group { TransformBaseIndex = 0 }, 0, frame0);

    Assert.That(frame0[0], Is.EqualTo(1f));
    Assert.That(frame0[1], Is.EqualTo(2f));
  }

  [Test]
  public void TestLoopingUsesExactAnimationDurationForWrapSegment() {
    var keyframes = new TtydGroupTransformKeyframes(
        [0f],
        animationLength: 4,
        loop: true,
        animationDuration: 3.5f);
    keyframes.AddDeltasForKeyframe(
        0f,
        [
            new GroupTransformDelta {
                IndexDelta = 0,
                ValueDelta = -80,
                InTangentDegrees = 0,
                OutTangentDegrees = 0,
            },
        ]);
    keyframes.AddDeltasForKeyframe(
        2f,
        [
            new GroupTransformDelta {
                IndexDelta = 0,
                ValueDelta = 80,
                InTangentDegrees = 0,
                OutTangentDegrees = 0,
            },
        ]);

    var baked = keyframes.BakeTransformsAtFrames();
    Span<float> frame3 = stackalloc float[1];
    baked.GetTransformsAtFrame(new Group { TransformBaseIndex = 0 }, 3, frame3);

    // After immediate deltas at t=0 (-5) and t=2 (+5), frame 3 wraps to t=0
    // delta (-5) over wrap duration (3.5 - 2 = 1.5), giving t = 2/3 and
    // Hermite weight (-2 * t^3 + 3 * t^2) = 20/27.
    Assert.That(frame3[0], Is.EqualTo(-100f / 27f).Within(1e-4f));
  }
}
