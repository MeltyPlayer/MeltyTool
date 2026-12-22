using System;
using System.Collections.Generic;
using System.Numerics;

using fin.animation.keyframes;
using fin.animation.types.quaternion;
using fin.animation.types.vector3;
using fin.data.indexable;

using readOnly;

namespace fin.model;

[GenerateReadOnly]
public partial interface IAnimationManager {
  new IReadOnlyList<IModelAnimation> Animations { get; }
  IModelAnimation AddAnimation();
  void RemoveAnimation(IModelAnimation animation);

  new IReadOnlyList<IMorphTarget> MorphTargets { get; }
  IReadOnlyMorphTarget DefaultMorphTarget { get; }
  IMorphTarget AddMorphTarget();
}

[GenerateReadOnly]
public partial interface IMorphTarget : INamed {
  new IReadOnlySparseIndexableDictionary<IReadOnlyVertex, Vector3> PositionMorphs {
    get;
  }

  new IReadOnlySparseIndexableDictionary<IReadOnlyVertex, Vector3> NormalMorphs {
    get;
  }

  IMorphTarget SetNewLocalPosition(IReadOnlyVertex vertex, Vector3 position);
  IMorphTarget SetNewLocalNormal(IReadOnlyVertex vertex, Vector3 normal);

  [Const]
  [KeepMutableType] IMorphTarget Clone();
}

// TODO: Support composite animations that are a sequence of sub-animations.
[GenerateReadOnly]
public partial interface IAnimation : INamed {
  new int FrameCount { get; set; }
  new float FrameRate { get; set; }
  new bool UseLoopingInterpolation { get; set; }
  new bool DisableNearestRotationFix { get; set; }
}

[GenerateReadOnly]
public partial interface IModelAnimation : IAnimation {
  new IReadOnlySparseIndexableDictionary<IReadOnlyBone, IBoneTracks>
      BoneTracks { get; }

  IBoneTracks GetOrCreateBoneTracks(IReadOnlyBone bone);

  new bool HasAnyMeshTracks { get; }

  new IReadOnlySparseIndexableDictionary<IReadOnlyMesh, IMeshTracks>
      MeshTracks { get; }

  IMeshTracks AddMeshTracks(IReadOnlyMesh mesh);

  new IReadOnlySparseIndexableDictionary<IReadOnlyTexture, ITextureTracks>
      TextureTracks { get; }

  ITextureTracks AddTextureTracks(IReadOnlyTexture texture);

  new IReadOnlyMorphTrack? MorphTrack { get; }
  IMorphTrack UseMorphTrack();


  // TODO: Allow setting looping behavior (once, back and forth, etc.)
}

[GenerateReadOnly]
public partial interface IAnimationData {
  new IAnimation Animation { get; }
}

[GenerateReadOnly]
public partial interface IBoneTracks : IAnimationData {
  new IReadOnlyBone Bone { get; }

  new IVector3Interpolatable? Translations { get; }
  new IQuaternionInterpolatable? Rotations { get; }
  new IVector3Interpolatable? Scales { get; }

  // Translation
  ISeparateVector3Keyframes<Keyframe<float>> UseSeparateTranslationKeyframes(
      int initialCapacity = 0)
    => this.UseSeparateTranslationKeyframes(initialCapacity,
                                            initialCapacity,
                                            initialCapacity);

  ISeparateVector3Keyframes<Keyframe<float>> UseSeparateTranslationKeyframes(
      int initialXCapacity,
      int initialYCapacity,
      int initialZCapacity);

  ISeparateVector3Keyframes<KeyframeWithTangents<float>>
      UseSeparateTranslationKeyframesWithTangents(int initialCapacity = 0)
    => this.UseSeparateTranslationKeyframesWithTangents(initialCapacity,
      initialCapacity,
      initialCapacity);

  ISeparateVector3Keyframes<KeyframeWithTangents<float>>
      UseSeparateTranslationKeyframesWithTangents(int initialXCapacity,
                                                  int initialYCapacity,
                                                  int initialZCapacity);

  ICombinedVector3Keyframes<Keyframe<Vector3>> UseCombinedTranslationKeyframes(
      int initialCapacity = 0);

  ICombinedVector3Keyframes<KeyframeWithTangents<Vector3>>
      UseCombinedTranslationKeyframesWithTangents(int initialCapacity = 0);

  IVector3Interpolatable UseDenseTranslationKeyframes(
      ReadOnlyMemory<Vector3> frames,
      float scale = 1f);

  // Rotation
  ISeparateQuaternionKeyframes<Keyframe<float>>
      UseSeparateQuaternionKeyframes(int initialCapacity = 0)
    => this.UseSeparateQuaternionKeyframes(initialCapacity,
                                           initialCapacity,
                                           initialCapacity,
                                           initialCapacity);

  ISeparateQuaternionKeyframes<Keyframe<float>>
      UseSeparateQuaternionKeyframes(int initialXCapacity,
                                     int initialYCapacity,
                                     int initialZCapacity,
                                     int initialWCapacity);

  ISeparateQuaternionKeyframes<KeyframeWithTangents<float>>
      UseSeparateQuaternionKeyframesWithTangents(int initialCapacity = 0)
    => this.UseSeparateQuaternionKeyframesWithTangents(initialCapacity,
      initialCapacity,
      initialCapacity,
      initialCapacity);

  ISeparateQuaternionKeyframes<KeyframeWithTangents<float>>
      UseSeparateQuaternionKeyframesWithTangents(int initialXCapacity,
                                                 int initialYCapacity,
                                                 int initialZCapacity,
                                                 int initialWCapacity);

  ICombinedQuaternionKeyframes<Keyframe<Quaternion>>
      UseCombinedQuaternionKeyframes(int initialCapacity = 0);

  IQuaternionInterpolatable UseDenseQuaternionKeyframes(
      ReadOnlyMemory<Quaternion> frames);

  ISeparateEulerRadiansKeyframes<Keyframe<float>>
      UseSeparateEulerRadiansKeyframes(int initialCapacity = 0)
    => this.UseSeparateEulerRadiansKeyframes(initialCapacity,
                                             initialCapacity,
                                             initialCapacity);

  ISeparateEulerRadiansKeyframes<Keyframe<float>>
      UseSeparateEulerRadiansKeyframes(int initialXCapacity,
                                       int initialYCapacity,
                                       int initialZCapacity);

  ISeparateEulerRadiansKeyframes<KeyframeWithTangents<float>>
      UseSeparateEulerRadiansKeyframesWithTangents(int initialCapacity = 0)
    => this.UseSeparateEulerRadiansKeyframesWithTangents(initialCapacity,
      initialCapacity,
      initialCapacity);

  ISeparateEulerRadiansKeyframes<KeyframeWithTangents<float>>
      UseSeparateEulerRadiansKeyframesWithTangents(int initialXCapacity,
                                                   int initialYCapacity,
                                                   int initialZCapacity);

  // Scale
  ISeparateVector3Keyframes<Keyframe<float>> UseSeparateScaleKeyframes(
      int initialCapacity = 0)
    => this.UseSeparateScaleKeyframes(initialCapacity,
                                      initialCapacity,
                                      initialCapacity);

  ISeparateVector3Keyframes<Keyframe<float>> UseSeparateScaleKeyframes(
      int initialXCapacity,
      int initialYCapacity,
      int initialZCapacity);

  ISeparateVector3Keyframes<KeyframeWithTangents<float>>
      UseSeparateScaleKeyframesWithTangents(int initialCapacity = 0)
    => this.UseSeparateScaleKeyframesWithTangents(initialCapacity,
                                                  initialCapacity,
                                                  initialCapacity);

  ISeparateVector3Keyframes<KeyframeWithTangents<float>>
      UseSeparateScaleKeyframesWithTangents(int initialXCapacity,
                                            int initialYCapacity,
                                            int initialZCapacity);

  ICombinedVector3Keyframes<Keyframe<Vector3>> UseCombinedScaleKeyframes(
      int initialCapacity = 0);

  ICombinedVector3Keyframes<KeyframeWithTangents<Vector3>>
      UseCombinedScaleKeyframesWithTangents(int initialCapacity = 0);
}

public enum MeshDisplayState {
  UNDEFINED,
  HIDDEN,
  VISIBLE,
}

[GenerateReadOnly]
public partial interface IMeshTracks {
  new IReadOnlyMesh Mesh { get; }
  new IStairStepKeyframes<MeshDisplayState> DisplayStates { get; }
}

[GenerateReadOnly]
public partial interface ITextureTracks {
  new IReadOnlyTexture Texture { get; }

  new IStairStepKeyframes<IReadOnlyTexture?>? FlipbookSwaps { get; }

  new ISeparateVector3Keyframes<KeyframeWithTangents<float>>? Translations {
    get;
  }

  new ISeparateEulerRadiansKeyframes<KeyframeWithTangents<float>>? Rotations {
    get;
  }

  new ISeparateVector3Keyframes<KeyframeWithTangents<float>>? Scales { get; }

  // Swaps
  IStairStepKeyframes<IReadOnlyTexture?> UseFlipbookSwapKeyframes(
      int initialCapacity = 0,
      int? animationLength = null);

  // Translation
  ISeparateVector3Keyframes<KeyframeWithTangents<float>>
      UseSeparateTranslationKeyframesWithTangents(int initialCapacity = 0,
                                                  int? animationLength = null)
    => this.UseSeparateTranslationKeyframesWithTangents(initialCapacity,
      initialCapacity,
      initialCapacity,
      animationLength);

  ISeparateVector3Keyframes<KeyframeWithTangents<float>>
      UseSeparateTranslationKeyframesWithTangents(int initialXCapacity,
                                                  int initialYCapacity,
                                                  int initialZCapacity,
                                                  int? animationLength = null);

  // Rotation
  ISeparateEulerRadiansKeyframes<KeyframeWithTangents<float>>
      UseSeparateRotationKeyframesWithTangents(int initialCapacity = 0,
                                               int? animationLength = null)
    => this.UseSeparateRotationKeyframesWithTangents(initialCapacity,
      initialCapacity,
      initialCapacity,
      animationLength);

  ISeparateEulerRadiansKeyframes<KeyframeWithTangents<float>>
      UseSeparateRotationKeyframesWithTangents(int initialXCapacity,
                                               int initialYCapacity,
                                               int initialZCapacity,
                                               int? animationLength = null);

  // Scale
  ISeparateVector3Keyframes<KeyframeWithTangents<float>>
      UseSeparateScaleKeyframesWithTangents(int initialCapacity = 0,
                                            int? animationLength = null)
    => this.UseSeparateScaleKeyframesWithTangents(initialCapacity,
                                                  initialCapacity,
                                                  initialCapacity,
                                                  animationLength);

  ISeparateVector3Keyframes<KeyframeWithTangents<float>>
      UseSeparateScaleKeyframesWithTangents(int initialXCapacity,
                                            int initialYCapacity,
                                            int initialZCapacity,
                                            int? animationLength = null);
}

[GenerateReadOnly]
public partial interface IMorphTrack {
  // TODO: Allow this to use non-stairstep interpolation
  // TODO: Allow weighted morph targets in a frame
  new IStairStepKeyframes<IReadOnlyMorphTarget> Keyframes { get; }
}

// TODO: Add a track for animating params, e.g. textures, UVs, frames.