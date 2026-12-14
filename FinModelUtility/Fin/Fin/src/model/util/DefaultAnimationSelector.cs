using System;
using System.Linq;
using System.Numerics;

namespace fin.model.util;

/// <summary>
/// Selects an appropriate initial animation for display so broken, zero-scale,
/// or far-away cutscene animations do not hide the model on load.
/// </summary>
public static class DefaultAnimationSelector {
  private const float CUTSCENE_MIN_DISTANCE_THRESHOLD = 10f;
  private const float MIN_VISIBLE_SCALE_THRESHOLD = 0.05f;

  public static IReadOnlyModelAnimation? SelectDefaultAnimation(
      IReadOnlyModel model) {
    var animations = model.AnimationManager.Animations;
    if (animations.Count <= 1) {
      return animations.FirstOrDefault();
    }

    var maxTranslation = CalculateInBoundsTranslationThreshold_(model);
    var bestTier = animations.Min(a => GetTier_(a, maxTranslation));

    var first = animations[0];
    if (GetTier_(first, maxTranslation) == bestTier) {
      return first;
    }

    IReadOnlyModelAnimation? firstBest = null;
    foreach (var animation in animations) {
      if (GetTier_(animation, maxTranslation) != bestTier) {
        continue;
      }

      firstBest ??= animation;
      if (animation.Name?.Contains("idle", StringComparison.OrdinalIgnoreCase) ==
          true) {
        return animation;
      }
    }

    return firstBest ?? first;
  }

  private static float CalculateInBoundsTranslationThreshold_(
      IReadOnlyModel model) {
    var maxRadiusSq = 0f;
    foreach (var vertex in model.Skin.Vertices) {
      maxRadiusSq = MathF.Max(maxRadiusSq, vertex.LocalPosition.LengthSquared());
    }

    var bindRadius = MathF.Sqrt(maxRadiusSq);
    return MathF.Max(CUTSCENE_MIN_DISTANCE_THRESHOLD, 5f * bindRadius);
  }

  private static int GetTier_(
      IReadOnlyModelAnimation animation,
      float maxTranslation) {
    var hasFrames = animation.FrameCount > 0;
    if (!hasFrames) {
      return 5;
    }

    var name = animation.Name;
    var isErrorName = name != null && name.StartsWith('*');
    if (isErrorName) {
      return 4;
    }

    var inBounds = GetMaxTranslationAtFrame0_(animation) <= maxTranslation;
    var visibleScale = !HasNearZeroScaleAtFrame0_(animation);
    var isCutsceneName = IsCutsceneName_(name);

    return (inBounds, visibleScale, !isCutsceneName) switch {
        (true, true, true) => 0,
        (true, true, false) => 1,
        (true, false, true) => 2,
        (true, false, false) => 3,
        _ => 3,
    };
  }

  private static bool IsCutsceneName_(string? name) {
    if (string.IsNullOrEmpty(name)) {
      return false;
    }

    return name.Contains("_se_", StringComparison.OrdinalIgnoreCase) ||
           name.StartsWith("se_", StringComparison.OrdinalIgnoreCase);
  }

  private static float GetMaxTranslationAtFrame0_(
      IReadOnlyModelAnimation animation) {
    var maxLenSq = 0f;
    foreach (var track in animation.BoneTracks) {
      var translations = track.Translations;
      if (translations is { HasAnyData: true } &&
          translations.TryGetAtFrameWithBinarySearch(0, out var translation)) {
        maxLenSq = MathF.Max(maxLenSq, translation.LengthSquared());
      }
    }

    return MathF.Sqrt(maxLenSq);
  }

  private static bool HasNearZeroScaleAtFrame0_(
      IReadOnlyModelAnimation animation) {
    foreach (var track in animation.BoneTracks) {
      var scales = track.Scales;
      if (scales is { HasAnyData: true } &&
          scales.TryGetAtFrameWithBinarySearch(0, out var scale)) {
        if (MathF.Abs(scale.X) < MIN_VISIBLE_SCALE_THRESHOLD &&
            MathF.Abs(scale.Y) < MIN_VISIBLE_SCALE_THRESHOLD &&
            MathF.Abs(scale.Z) < MIN_VISIBLE_SCALE_THRESHOLD) {
          return true;
        }
      }
    }

    return false;
  }
}

