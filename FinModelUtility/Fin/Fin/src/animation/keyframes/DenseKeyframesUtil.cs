using System;
using System.Runtime.CompilerServices;

using fin.animation.interpolation;
using fin.math;
using fin.util.optional;

namespace fin.animation.keyframes;

internal static class DenseKeyframesUtil {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static bool TryResolveSampleIndices(
      int frameCount,
      float frame,
      ISharedInterpolationConfig sharedConfig,
      out int index0,
      out int index1,
      out float t) {
    if (frameCount <= 0) {
      index0 = 0;
      index1 = 0;
      t = 0;
      return false;
    }

    var looping = sharedConfig.Looping;
    var animationLength = sharedConfig.AnimationLength;
    if (looping) {
      if (animationLength <= 0) {
        index0 = 0;
        index1 = 0;
        t = 0;
        return false;
      }

      frame = frame.Mod0ToMax(animationLength);
    }

    if (frame < 0) {
      index0 = 0;
      index1 = 0;
      t = 0;
      return false;
    }

    if (frameCount == 1) {
      index0 = 0;
      index1 = 0;
      t = 0;
      return true;
    }

    var lastIndex = frameCount - 1;
    if (frame >= lastIndex) {
      index0 = lastIndex;
      if (!looping) {
        index1 = lastIndex;
        t = 0;
        return true;
      }

      index1 = 0;
      var duration = animationLength - lastIndex;
      t = duration > 0 ? (frame - lastIndex) / duration : 0;
      return true;
    }

    index0 = (int) frame;
    t = frame - index0;
    index1 = t == 0 ? index0 : index0 + 1;
    return true;
  }

  public static void FillAllFramesSlow<T>(
      IInterpolatable<T> source,
      Span<T> dst,
      IOptional<T>? defaultValue) {
    T def = default!;
    defaultValue?.Try(out def);
    dst.Fill(def);
    if (!source.HasAnyData) {
      return;
    }

    for (var i = 0; i < dst.Length; ++i) {
      if (source.TryGetAtFrameWithBinarySearch(i, out var value)) {
        dst[i] = value;
      }
    }
  }
}

internal sealed class DenseAdvancingInterpolator<T>(IInterpolatable<T> impl)
    : IAdvancingInterpolator<T> {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryGetAtFrame(float frame, out T value)
    => impl.TryGetAtFrameWithBinarySearch(frame, out value);
}
