using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;

using fin.animation.interpolation;
using fin.animation.keyframes;
using fin.util.optional;

namespace fin.animation.types.vector3;

/// <summary>
/// Read-only dense per-frame <see cref="Vector3"/> track backed by shared <see cref="ReadOnlyMemory{Vector3}"/> with an optional uniform scale.
/// </summary>
public sealed class DenseVector3Keyframes(
    ISharedInterpolationConfig sharedConfig,
    ReadOnlyMemory<Vector3> frames,
    float scale = 1f,
    IOptional<Vector3>? defaultValue = null)
    : IVector3Interpolatable {
  public bool HasAnyData => !frames.IsEmpty;

  public int AnimationLength => sharedConfig.AnimationLength;
  public bool Looping => sharedConfig.Looping;

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryGetAtFrameWithBinarySearch(float frame, out Vector3 value) {
    var span = frames.Span;
    if (!DenseKeyframesUtil.TryResolveSampleIndices(
            span.Length,
            frame,
            sharedConfig,
            out var index0,
            out var index1,
            out var t)) {
      if (defaultValue?.Try(out value) ?? false) {
        return true;
      }

      value = default;
      return false;
    }

    var v0 = span[index0] * scale;
    if (t == 0 || index0 == index1) {
      value = v0;
      return true;
    }

    var v1 = span[index1] * scale;
    value = v0 * (1 - t) + v1 * t;
    return true;
  }

  public void GetAllFrames(Span<Vector3> dst) {
    var span = frames.Span;
    if (span.Length >= dst.Length && !dst.IsEmpty) {
      if (scale == 1f) {
        span[..dst.Length].CopyTo(dst);
      } else {
        for (var i = 0; i < dst.Length; ++i) {
          dst[i] = span[i] * scale;
        }
      }
      return;
    }

    DenseKeyframesUtil.FillAllFramesSlow(this, dst, defaultValue);
  }

  public bool TryGetSimpleKeyframes(
      out IReadOnlyList<(float frame, Vector3 value)> keyframes,
      out IReadOnlyList<(Vector3 tangentIn, Vector3 tangentOut)>?
          tangentKeyframes) {
    keyframes = null!;
    tangentKeyframes = null;
    return false;
  }

  public IAdvancingInterpolator<Vector3> GetAdvancingInterpolator()
    => new DenseAdvancingInterpolator<Vector3>(this);
}
