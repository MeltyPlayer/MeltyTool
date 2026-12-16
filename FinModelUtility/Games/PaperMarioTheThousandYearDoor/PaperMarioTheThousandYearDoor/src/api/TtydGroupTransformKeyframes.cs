using ttyd.schema.model.blocks;

namespace ttyd.api;

// TODO: Optimize this
public sealed class TtydGroupTransformKeyframes(
    float[] initialTransforms,
    int animationLength,
    bool loop = false,
    float? animationDuration = null) {
  private readonly
      List<(float keyframe, IReadOnlyList<GroupTransformDelta> deltas)>
      keyframeTimesAndDeltas_ = [];

  public void AddDeltasForKeyframe(
      float keyframe,
      ReadOnlySpan<GroupTransformDelta> deltas) {
      this.keyframeTimesAndDeltas_.Add((keyframe, deltas.ToArray()));
    }

  public IGroupTransformBakedFrames BakeTransformsAtFrames() {
      var allTransformFrames
          = new float[initialTransforms.Length * animationLength];

      for (var i = 0; i < animationLength; ++i) {
        this.EvaluateAtFrame_(
            i,
            allTransformFrames.AsSpan(
                initialTransforms.Length * i,
                initialTransforms.Length));
      }

      return new TtydGroupTransformBakedFrames(initialTransforms.Length,
                                               allTransformFrames);
    }

  public TtydBakedTransformKeyframes BakeTransformSamples() {
      var sampleTimes = this.CollectSampleFrames_();
      var outTransformFrames
          = new float[initialTransforms.Length * sampleTimes.Length];
      var inTransformFrames = new float[]?[sampleTimes.Length];

      for (var s = 0; s < sampleTimes.Length; ++s) {
        var frame = sampleTimes[s];
        this.EvaluateAtFrame_(
            frame,
            outTransformFrames.AsSpan(
                initialTransforms.Length * s,
                initialTransforms.Length));

        if (this.HasSteppedDiscontinuityAtFrame_(frame, out var firstKfAtFrame)) {
          var inTransforms = new float[initialTransforms.Length];
          this.EvaluateBeforeFrame_(frame, firstKfAtFrame, inTransforms);
          inTransformFrames[s] = inTransforms;
        }
      }

      return new TtydBakedTransformKeyframes(
          initialTransforms.Length,
          sampleTimes,
          outTransformFrames,
          inTransformFrames);
    }

  private float[] CollectSampleFrames_() {
      var samples = new List<float>(animationLength);
      for (var i = 0; i < animationLength; ++i) {
        samples.Add(i);
      }

      foreach (var (keyframeTime, deltas) in this.keyframeTimesAndDeltas_) {
        if (keyframeTime <= 0 || keyframeTime >= animationLength) {
          continue;
        }
        if (keyframeTime == MathF.Floor(keyframeTime)) {
          continue;
        }
        if (HasAnySteppedDelta_(deltas) && !samples.Contains(keyframeTime)) {
          samples.Add(keyframeTime);
        }
      }

      samples.Sort();
      return samples.ToArray();
    }

  private static bool HasAnySteppedDelta_(IReadOnlyList<GroupTransformDelta> deltas) {
      foreach (var delta in deltas) {
        if (delta.OutTangentDegrees is >= 89 or <= -89) {
          return true;
        }
      }
      return false;
    }

  private bool HasSteppedDiscontinuityAtFrame_(float frame, out int firstKfAtFrame) {
      firstKfAtFrame = -1;
      var count = this.keyframeTimesAndDeltas_.Count;
      if (count <= 1) {
        return false;
      }

      for (var i = 0; i < count; ++i) {
        if (this.keyframeTimesAndDeltas_[i].keyframe == frame) {
          firstKfAtFrame = i;
          break;
        }
      }

      if (firstKfAtFrame < 0) {
        return false;
      }
      if (firstKfAtFrame == 0 && !loop) {
        return false;
      }

      for (var i = firstKfAtFrame;
           i < count && this.keyframeTimesAndDeltas_[i].keyframe == frame;
           ++i) {
        if (HasAnySteppedDelta_(this.keyframeTimesAndDeltas_[i].deltas)) {
          return true;
        }
      }

      return false;
    }

  /// <summary>
  ///   Shamelessly stolen from:
  ///   https://github.com/naclomi/noclip.website/blob/8b0de601d6d8f596683f0bdee61a9681a42512f9/src/PaperMarioTTYD/AnimGroup.ts#L903
  /// </summary>
  // TODO: Optimize this
  private void EvaluateAtFrame_(
      float frame,
      Span<float> allTransformsAtFrame) {
      initialTransforms.CopyTo(allTransformsAtFrame);

      if (this.keyframeTimesAndDeltas_.Count == 0) {
        return;
      }

      if (this.keyframeTimesAndDeltas_.Count == 1) {
        AnimationUpdateFrameImmediate_(this.keyframeTimesAndDeltas_[0].deltas,
                                       allTransformsAtFrame);
        return;
      }

      // Find the last keyframe with time <= frame (kf0) and the following
      // keyframe (kf1), holding kf0 when !loop or wrapping to 0 when loop:
      //   main.dol file 0x03BF80..0x03C0EC (RAM 0x8003EF80..0x8003F0EC).
      var kf0 = this.FindPrecedingKeyframeIndex_(frame);
      if (kf0 < 0) {
        return;
      }

      for (var i = 0; i <= kf0; ++i) {
        AnimationUpdateFrameImmediate_(this.keyframeTimesAndDeltas_[i].deltas,
                                       allTransformsAtFrame);
      }

      var kf1 = kf0 + 1;
      if (kf1 >= this.keyframeTimesAndDeltas_.Count) {
        if (!loop) {
          return;
        }

        kf1 = 0;
      }

      var (time0, _) = this.keyframeTimesAndDeltas_[kf0];
      var (time1, deltas1) = this.keyframeTimesAndDeltas_[kf1];

      var wrapDuration = animationDuration ?? animationLength;
      var duration = kf1 == 0 ? wrapDuration - time0 : time1 - time0;
      if (duration <= 0) {
        return;
      }

      var t = (frame - time0) / duration;
      AnimationUpdateFrame_(deltas1, allTransformsAtFrame, t, duration);
    }

  private void EvaluateBeforeFrame_(
      float frame,
      int firstKfAtFrame,
      Span<float> allTransformsBeforeFrame) {
      initialTransforms.CopyTo(allTransformsBeforeFrame);

      var count = this.keyframeTimesAndDeltas_.Count;
      if (count <= 1) {
        return;
      }

      if (frame == 0) {
        var lastTime = this.keyframeTimesAndDeltas_[^1].keyframe;
        var wrapDuration = animationDuration ?? animationLength;
        var wrapSegmentDuration = wrapDuration - lastTime;
        for (var i = 0; i < count; ++i) {
          AnimationUpdateFrameImmediate_(this.keyframeTimesAndDeltas_[i].deltas,
                                         allTransformsBeforeFrame);
        }
        if (wrapSegmentDuration > 0) {
          AnimationUpdateFrame_(
              this.keyframeTimesAndDeltas_[0].deltas,
              allTransformsBeforeFrame,
              1f,
              wrapSegmentDuration);
        }
        return;
      }

      var kfIn = firstKfAtFrame - 1;
      if (kfIn < 0) {
        return;
      }

      for (var i = 0; i <= kfIn; ++i) {
        AnimationUpdateFrameImmediate_(this.keyframeTimesAndDeltas_[i].deltas,
                                       allTransformsBeforeFrame);
      }

      var duration = frame - this.keyframeTimesAndDeltas_[kfIn].keyframe;
      if (duration > 0) {
        AnimationUpdateFrame_(
            this.keyframeTimesAndDeltas_[firstKfAtFrame].deltas,
            allTransformsBeforeFrame,
            1f,
            duration);
      }
    }

  /// <summary>
  ///   Returns the largest keyframe index whose time is &lt;= frame:
  ///   main.dol file 0x03BF80..0x03BFC0 (RAM 0x8003EF80..0x8003EFC0).
  /// </summary>
  private int FindPrecedingKeyframeIndex_(float frame) {
      for (var i = 0; i < this.keyframeTimesAndDeltas_.Count; ++i) {
        var (keyframeTime, _) = this.keyframeTimesAndDeltas_[i];
        if (keyframeTime > frame) {
          return i - 1;
        }
      }

      return this.keyframeTimesAndDeltas_.Count - 1;
    }

  /// <summary>
  ///   Shamelessly stolen from:
  ///   https://github.com/naclomi/noclip.website/blob/8b0de601d6d8f596683f0bdee61a9681a42512f9/src/PaperMarioTTYD/AnimGroup.ts#L840
  /// </summary>
  // TODO: Optimize this
  private static void AnimationUpdateFrameImmediate_(
      IReadOnlyList<GroupTransformDelta> deltas,
      Span<float> allTransformsAtFrame) {
      var transformIndexAccumulator = 0;

      foreach (var delta in deltas) {
        transformIndexAccumulator += delta.IndexDelta;
        var valueDelta = delta.ValueDelta / 16f;
        allTransformsAtFrame[transformIndexAccumulator] += valueDelta;
      }
    }

  private static void AnimationUpdateFrame_(
      IReadOnlyList<GroupTransformDelta> deltas,
      Span<float> allTransformsAtFrame,
      float t,
      float duration) {
      var transformIndexAccumulator = 0;

      var t2 = t * t;
      var t3 = t2 * t;

      foreach (var delta in deltas) {
        transformIndexAccumulator += delta.IndexDelta;

        // Step/out-of-range tangents (>= 89 or <= -89, e.g. 90 deg) hold the
        // previous keyframe's value until frame >= next keyframe time:
        //   main.dol file 0x03D4A0..0x03D530 (RAM 0x800404A0..0x80040530).
        if (delta.OutTangentDegrees is >= 89 or <= -89) {
          continue;
        }

        var valueDelta = delta.ValueDelta / 16f;

        var tangentIn = TtydTangents.GetTangent(delta.InTangentDegrees);
        var tangentOut = TtydTangents.GetTangent(delta.OutTangentDegrees);

        allTransformsAtFrame[transformIndexAccumulator] += (float) (
            (1.0 * t3 + -1.0 * t2 + 0.0 * t) * (duration * tangentOut) +
            (-2.0 * t3 + 3.0 * t2 + 0.0 * t) * valueDelta +
            (1.0 * t3 + -2.0 * t2 + 1.0 * t) * (duration * tangentIn)
        );
      }
    }
}