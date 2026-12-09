using System.Runtime.CompilerServices;

using fin.animation.keyframes;
using fin.math.interpolation;

namespace fin.animation.interpolation;

public static class InterpolationUtil {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static void GetNormalizedFrameRange_<TKeyframe>(
      TKeyframe from,
      TKeyframe to,
      float frame,
      ISharedInterpolationConfig sharedInterpolationConfig,
      out float fromFrame,
      out float toFrame)
      where TKeyframe : IKeyframe {
    fromFrame = from.Frame;
    toFrame = to.Frame;

    if (toFrame < fromFrame) {
      var animationLength = sharedInterpolationConfig.AnimationLength;

      if (frame >= fromFrame) {
        toFrame += animationLength;
      } else {
        fromFrame -= animationLength;
      }
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void GetTAndDuration<TKeyframe>(
      TKeyframe from,
      TKeyframe to,
      float frame,
      ISharedInterpolationConfig sharedInterpolationConfig,
      out float t,
      out float duration)
      where TKeyframe : IKeyframe {
    GetNormalizedFrameRange_(from,
                             to,
                             frame,
                             sharedInterpolationConfig,
                             out var fromFrame,
                             out var toFrame);

    duration = toFrame - fromFrame;
    t = (frame - fromFrame) / duration;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static bool TryToGetHermiteCoefficients<TKeyframe>(
      TKeyframe from,
      TKeyframe to,
      float frame,
      ISharedInterpolationConfig sharedInterpolationConfig,
      out float fromCoefficient,
      out float toCoefficient,
      out float oneCoefficient)
      where TKeyframe : IKeyframeWithTangents {
    var tangentOut = from.TangentOut;
    var tangentIn = to.TangentIn;
    if (tangentOut != null && tangentIn != null) {
      GetNormalizedFrameRange_(from,
                               to,
                               frame,
                               sharedInterpolationConfig,
                               out var fromFrame,
                               out var toFrame);
      HermiteInterpolationUtil.GetCoefficients(
          fromFrame,
          tangentOut.Value,
          toFrame,
          tangentIn.Value,
          frame,
          out fromCoefficient,
          out toCoefficient,
          out oneCoefficient);
      return true;
    }

    fromCoefficient = toCoefficient = oneCoefficient = 0;
    return false;
  }
}