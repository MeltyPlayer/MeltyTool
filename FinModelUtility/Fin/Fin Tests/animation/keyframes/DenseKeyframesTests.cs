using System;
using System.Numerics;

using fin.animation.interpolation;
using fin.animation.types.quaternion;
using fin.animation.types.vector3;
using fin.util.optional;

using NUnit.Framework;

namespace fin.animation.keyframes;

public sealed class DenseKeyframesTests {
  [Test]
  [TestCase(false)]
  [TestCase(true)]
  public void TestDenseQuaternionMatchesCombined(bool looping) {
    var config = new SharedInterpolationConfig {
        AnimationLength = 5,
        Looping = looping,
    };
    var defaultVal = Optional.Of(new Quaternion(0, 0, 0, 1));
    Quaternion[] samples = [
        Quaternion.Normalize(new Quaternion(0.1f, 0.2f, 0.3f, 0.9f)),
        Quaternion.Normalize(new Quaternion(-0.2f, -0.4f, 0.1f, -0.8f)),
        Quaternion.Normalize(new Quaternion(0.5f, 0.1f, -0.3f, 0.8f)),
        Quaternion.Normalize(new Quaternion(0.2f, -0.5f, 0.4f, 0.7f)),
        Quaternion.Normalize(new Quaternion(-0.3f, 0.2f, 0.1f, 0.9f)),
    ];

    var combined = new CombinedQuaternionKeyframes<Keyframe<Quaternion>>(
        config,
        QuaternionKeyframeInterpolator.Instance,
        new IndividualInterpolationConfig<Quaternion> { DefaultValue = defaultVal });
    for (var i = 0; i < samples.Length; ++i) {
      combined.SetKeyframe(i, samples[i]);
    }

    var dense = new DenseQuaternionKeyframes(config, samples, defaultVal);

    AssertTracksMatch_(combined, dense, 5);
  }

  [Test]
  [TestCase(false, 1f)]
  [TestCase(true, 1f)]
  [TestCase(false, 1.35f)]
  [TestCase(true, 0.75f)]
  public void TestDenseVector3WithScaleMatchesCombined(
      bool looping,
      float scale) {
    var config = new SharedInterpolationConfig {
        AnimationLength = 4,
        Looping = looping,
    };
    var defaultVal = Optional.Of(new Vector3(-1, -2, -3));
    Vector3[] samples = [
        new(1, 2, 3),
        new(4, -5, 6),
        new(-7, 8, 9),
        new(10, 11, -12),
    ];

    var combined = new CombinedVector3Keyframes<Keyframe<Vector3>>(
        config,
        Vector3KeyframeInterpolator.Instance,
        new IndividualInterpolationConfig<Vector3> { DefaultValue = defaultVal });
    for (var i = 0; i < samples.Length; ++i) {
      combined.SetKeyframe(i, samples[i] * scale);
    }

    var dense = new DenseVector3Keyframes(config, samples, scale, defaultVal);

    AssertTracksMatch_(combined, dense, 4);
  }

  [Test]
  public void TestDenseSingleAndEmptyTracks() {
    var config = new SharedInterpolationConfig { AnimationLength = 3, Looping = true };
    var defaultVec = Optional.Of(new Vector3(9, 8, 7));

    var emptyDense = new DenseVector3Keyframes(config, ReadOnlyMemory<Vector3>.Empty, 2f, defaultVec);
    Assert.That(emptyDense.HasAnyData, Is.False);
    Assert.That(emptyDense.TryGetAtFrameWithBinarySearch(1.5f, out var val), Is.True);
    Assert.That(val, Is.EqualTo(new Vector3(9, 8, 7)));

    var singleDense = new DenseVector3Keyframes(config, new[] { new Vector3(1, 2, 3) }, 2f, defaultVec);
    Assert.That(singleDense.HasAnyData, Is.True);
    Assert.That(singleDense.TryGetAtFrameWithBinarySearch(2.5f, out val), Is.True);
    Assert.That(val, Is.EqualTo(new Vector3(2, 4, 6)));
  }

  private static void AssertTracksMatch_<T>(
      IInterpolatable<T> expected,
      IInterpolatable<T> actual,
      int length) where T : struct {
    Assert.That(actual.HasAnyData, Is.EqualTo(expected.HasAnyData));
    Assert.That(actual.AnimationLength, Is.EqualTo(expected.AnimationLength));
    Assert.That(actual.Looping, Is.EqualTo(expected.Looping));

    var expectedAll = new T[length];
    var actualAll = new T[length];
    expected.GetAllFrames(expectedAll);
    actual.GetAllFrames(actualAll);
    Assert.That(actualAll, Is.EqualTo(expectedAll));

    var expectedAdv = expected.GetAdvancingInterpolator();
    var actualAdv = actual.GetAdvancingInterpolator();

    float[] probeFrames = [-0.5f, 0f, 0.25f, 1f, 1.75f, 2f, 3.0f, 3.5f, 4.25f, 5.5f];
    foreach (var f in probeFrames) {
      var eOk = expected.TryGetAtFrameWithBinarySearch(f, out var eVal);
      var aOk = actual.TryGetAtFrameWithBinarySearch(f, out var aVal);
      Assert.That(aOk, Is.EqualTo(eOk), $"Binary search presence mismatch at frame {f}");
      if (eOk) {
        AssertApproximatelyEqual_(eVal, aVal, f);
      }

      if (f >= 0) {
        var eAdvOk = expectedAdv.TryGetAtFrame(f, out var eAdvVal);
        var aAdvOk = actualAdv.TryGetAtFrame(f, out var aAdvVal);
        Assert.That(aAdvOk, Is.EqualTo(eAdvOk), $"Advancing presence mismatch at frame {f}");
        if (eAdvOk) {
          AssertApproximatelyEqual_(eAdvVal, aAdvVal, f);
        }
      }
    }
  }

  private static void AssertApproximatelyEqual_<T>(T expected, T actual, float frame) {
    if (expected is Quaternion eq && actual is Quaternion aq) {
      Assert.That(aq.X, Is.EqualTo(eq.X).Within(1e-5f), $"Q.X at frame {frame}");
      Assert.That(aq.Y, Is.EqualTo(eq.Y).Within(1e-5f), $"Q.Y at frame {frame}");
      Assert.That(aq.Z, Is.EqualTo(eq.Z).Within(1e-5f), $"Q.Z at frame {frame}");
      Assert.That(aq.W, Is.EqualTo(eq.W).Within(1e-5f), $"Q.W at frame {frame}");
    } else if (expected is Vector3 ev && actual is Vector3 av) {
      Assert.That(av.X, Is.EqualTo(ev.X).Within(1e-5f), $"V.X at frame {frame}");
      Assert.That(av.Y, Is.EqualTo(ev.Y).Within(1e-5f), $"V.Y at frame {frame}");
      Assert.That(av.Z, Is.EqualTo(ev.Z).Within(1e-5f), $"V.Z at frame {frame}");
    } else {
      Assert.That(actual, Is.EqualTo(expected));
    }
  }
}

