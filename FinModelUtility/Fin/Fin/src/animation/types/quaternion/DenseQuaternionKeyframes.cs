using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;

using fin.animation.interpolation;
using fin.animation.keyframes;
using fin.math.rotations;
using fin.util.optional;

namespace fin.animation.types.quaternion;

/// <summary>
/// Read-only dense per-frame quaternion track backed by shared <see cref="ReadOnlyMemory{Quaternion}"/>.
/// </summary>
public sealed class DenseQuaternionKeyframes(
    ISharedInterpolationConfig sharedConfig,
    ReadOnlyMemory<Quaternion> frames,
    IOptional<Quaternion>? defaultValue = null)
    : IQuaternionInterpolatable {
  public bool HasAnyData => !frames.IsEmpty;

  public int AnimationLength => sharedConfig.AnimationLength;
  public bool Looping => sharedConfig.Looping;

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryGetAtFrameWithBinarySearch(float frame, out Quaternion value) {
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

    var q1 = span[index0];
    if (t == 0 || index0 == index1) {
      value = q1;
      return true;
    }

    var q2 = span[index1];
    if (Quaternion.Dot(q1, q2) < 0) {
      q2 = -q2;
    }

    value = QuaternionUtil.Slerp(q1, q2, t);
    return true;
  }

  public void GetAllFrames(Span<Quaternion> dst) {
    var span = frames.Span;
    if (span.Length >= dst.Length && !dst.IsEmpty) {
      span[..dst.Length].CopyTo(dst);
      return;
    }

    DenseKeyframesUtil.FillAllFramesSlow(this, dst, defaultValue);
  }

  public bool TryGetSimpleKeyframes(
      out IReadOnlyList<(float frame, Quaternion value)> keyframes,
      out IReadOnlyList<(Quaternion tangentIn, Quaternion tangentOut)>?
          tangentKeyframes) {
    keyframes = null!;
    tangentKeyframes = null;
    return false;
  }

  public IAdvancingInterpolator<Quaternion> GetAdvancingInterpolator()
    => new DenseAdvancingInterpolator<Quaternion>(this);
}
