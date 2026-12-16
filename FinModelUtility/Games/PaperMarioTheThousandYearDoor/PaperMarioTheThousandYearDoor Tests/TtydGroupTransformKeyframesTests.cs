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

  [Test]
  public void TestSteppedDeltasHoldValueUntilKeyframeTime() {
    var keyframes = new TtydGroupTransformKeyframes(
        [0f, 0f],
        animationLength: 3,
        loop: false);
    keyframes.AddDeltasForKeyframe(0f, []);
    keyframes.AddDeltasForKeyframe(
        1f,
        [
            new GroupTransformDelta {
                IndexDelta = 0,
                ValueDelta = 16,
            },
        ]);
    keyframes.AddDeltasForKeyframe(
        2f,
        [
            new GroupTransformDelta {
                IndexDelta = 0,
                ValueDelta = 48,
                InTangentDegrees = 0,
                OutTangentDegrees = 90,
            },
            new GroupTransformDelta {
                IndexDelta = 1,
                ValueDelta = 32,
                InTangentDegrees = 0,
                OutTangentDegrees = 0,
            },
        ]);

    var samples = keyframes.BakeTransformSamples();
    var group = new Group { TransformBaseIndex = 0 };
    Span<float> inBuf = stackalloc float[2];
    Span<float> outBuf = stackalloc float[2];

    Assert.That(samples.SampleCount, Is.EqualTo(3));
    Assert.That(samples.HasDiscontinuity(2), Is.True);

    samples.GetTransformsIn(group, 2, 0, inBuf);
    samples.GetTransformsOut(group, 2, 0, outBuf);

    // Channel 0 is stepped (out=90), so before t=2 it holds t=1's value (1.0)
    // and jumps to 1.0 + 3.0 = 4.0 at t=2. Channel 1 is smooth, reaching 2.0
    // on both sides of t=2.
    Assert.That(inBuf[0], Is.EqualTo(1f));
    Assert.That(outBuf[0], Is.EqualTo(4f));
    Assert.That(inBuf[1], Is.EqualTo(2f));
    Assert.That(outBuf[1], Is.EqualTo(2f));
  }

  [Test]
  public void TestFractionalSteppedKeyframeIsIncludedInSamples() {
    var keyframes = new TtydGroupTransformKeyframes(
        [0f],
        animationLength: 3,
        loop: false);
    keyframes.AddDeltasForKeyframe(0f, []);
    keyframes.AddDeltasForKeyframe(
        1.5f,
        [
            new GroupTransformDelta {
                IndexDelta = 0,
                ValueDelta = 32,
                InTangentDegrees = 0,
                OutTangentDegrees = -89,
            },
        ]);

    var samples = keyframes.BakeTransformSamples();
    var group = new Group { TransformBaseIndex = 0 };
    Span<float> inBuf = stackalloc float[1];
    Span<float> outBuf = stackalloc float[1];

    Assert.That(samples.SampleCount, Is.EqualTo(4));
    Assert.That(samples.GetFrame(2), Is.EqualTo(1.5f));
    Assert.That(samples.HasDiscontinuity(2), Is.True);

    samples.GetTransformsIn(group, 2, 0, inBuf);
    samples.GetTransformsOut(group, 2, 0, outBuf);
    Assert.That(inBuf[0], Is.EqualTo(0f));
    Assert.That(outBuf[0], Is.EqualTo(2f));
  }
}
