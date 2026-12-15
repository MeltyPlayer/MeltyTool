using System.Numerics;

using fin.animation.keyframes;
using fin.data.dictionaries;
using fin.data.queues;
using fin.image;
using fin.io;
using fin.math;
using fin.math.rotations;
using fin.model;
using fin.model.impl;
using fin.model.io;
using fin.model.io.importers;
using fin.model.util;
using fin.util.enums;

using gdl.schema.anim;
using gdl.schema.objects;

using schema.binary;

namespace gdl.api;

public sealed class GauntletDarkLegacyModelFileBundle
    : IModelFileBundle<GauntletDarkLegacyModelFileBundle,
        GauntletDarkLegacyModelImporter> {
  public required IReadOnlyTreeFile ObjectsFile { get; init; }
  public required IReadOnlyTreeFile AnimFile { get; init; }
  public required IReadOnlyTreeFile TexturesFile { get; init; }

  public IReadOnlyTreeFile MainFile => this.ObjectsFile;

  public bool UseSubMeshes { get; init; }
  public bool IncludeMeshAnimations { get; init; } = true;
}

public sealed class GauntletDarkLegacyModelImporter
    : IModelImporter<GauntletDarkLegacyModelImporter,
        GauntletDarkLegacyModelFileBundle> {
  public IModel Import(GauntletDarkLegacyModelFileBundle fileBundle) {
    var objects = fileBundle.ObjectsFile.ReadNew<Objects>();
    var anim = fileBundle.AnimFile.ReadNew<Anim>();

    return ImportImpl(
        fileBundle,
        new HashSet<IReadOnlyStandaloneFile>([
            fileBundle.ObjectsFile,
            fileBundle.AnimFile,
            fileBundle.TexturesFile,
        ]),
        objects,
        anim,
        fileBundle.TexturesFile,
        new Dictionary<int, IReadOnlyImage>(),
        null,
        default);
  }

  public static IModel ImportImpl(
      GauntletDarkLegacyModelFileBundle fileBundle,
      IReadOnlySet<IReadOnlyStandaloneFile> files,
      Objects objects,
      Anim anim,
      IReadOnlyStandaloneFile texturesFile,
      Dictionary<int, IReadOnlyImage> textureImageCache,
      string? rootObjectName,
      MbFlags worldObjectMbFlags) {
    var finModel = new ModelImpl {
        FileBundle = fileBundle,
        Files = files,
    };

    using var textureBr = texturesFile.OpenReadAsBinary(Endianness.BigEndian);
    var lazyFinMaterials =
        new LazyGdlMaterials(finModel, textureImageCache, textureBr, objects);

    var gdlNodeAndFinBonesByMeshNamePart
        = new Dictionary<string, (ANodeInfo, IReadOnlyBone)>();

    var createdAnimations =
        new List<(ATreeInfo skeleton,
          IModelAnimation finAnimation,
          GdlCompositeAnimationTable.ResolvedAnimation logicalAnimation,
          int[] partStartFrames)>();

    IBone? weaponBone = null;
    var finBones = new List<IReadOnlyBone>();
    foreach (var gdlSkeleton in anim.Atrees) {
      var gdlBones = gdlSkeleton.Data.ANodeInfos;

      var gdlBonesByParent = new ListDictionary<ANodeInfo?, ANodeInfo>();
      foreach (var gdlBone in gdlBones) {
        gdlBonesByParent.Add(
            gdlBone.ParentId == -1 ? null : gdlBones[gdlBone.ParentId],
            gdlBone);
      }

      var boneQueue = new FinTuple2Queue<ANodeInfo, IBone>(
          gdlBonesByParent[null]
              .Select(rootGdlBone => (rootGdlBone, finModel.Skeleton.Root)));
      var finBoneByGdlBone = new Dictionary<ANodeInfo, IReadOnlyBone>();

      while (boneQueue.TryDequeue(out var gdlANodeInfo,
                                  out var finParentBone)) {
        var initialPosition = gdlANodeInfo.InitialPosition;

        // For some inexplicable reason, the meshes are mirrored.
        initialPosition.X *= -1;

        var worldMatrix = Matrix4x4.CreateTranslation(initialPosition);

        var finBone = finParentBone.AddChild(worldMatrix);
        finBone.Name = gdlANodeInfo.MbDesc;

        finBones.Add(finBone);
        finBoneByGdlBone[gdlANodeInfo] = finBone;

        // Fuck, man. There are way easier ways to do this... why the fuck did
        // Midway not use integer IDs to link bones/meshes??????
        if (gdlANodeInfo.Type is AnimType.OBJ_ANIM) {
          if (gdlSkeleton.Data.ObjectAnimationHeader
                         .ObjectAnimationSequencesByBone.TryGetList(
                             gdlANodeInfo,
                             out var objectAnimations) &&
              objectAnimations.Count > 0) {
            foreach (var objectAnimation in objectAnimations) {
              if (GdlCompositeAnimationTable.TrySplitObjectAnimationMeshName(
                      objectAnimation.Name,
                      out var meshNamePrefix,
                      out _,
                      out _)) {
                gdlNodeAndFinBonesByMeshNamePart[meshNamePrefix]
                    = (gdlANodeInfo, finBone);
              }
            }
          }
        } else {
          gdlNodeAndFinBonesByMeshNamePart[gdlANodeInfo.MbDesc]
              = (gdlANodeInfo, finBone);
        }

        SetFaceTowardsCamera(finBone, gdlANodeInfo.MbFlags);

        // HACK: Need to manually attach the bone to the right wrist.
        // This is fucking stupid. Why is the weapon's parent bone not set?
        if (finBone.Name is "R_WRIST") {
          weaponBone = finBone.AddChild(Vector3.Zero);
          weaponBone.Name = "WEAPON";
        }

        if (gdlBonesByParent.TryGetList(gdlANodeInfo, out var childGdlBones)) {
          boneQueue.Enqueue(
              childGdlBones.Select(childGdlBone => (childGdlBone, finBone)));
        }
      }

      var gdlAnimationData = gdlSkeleton.Data.SkeletalAnimationHeader;
      var gdlAnimationHeaders = gdlSkeleton.Data.ATreeSequences;

      // TODO: Migrate to Fin composite sub-animation sequences once supported.
      var logicalAnimations
          = GdlCompositeAnimationTable.BuildLogicalAnimations(
              gdlAnimationHeaders);

      foreach (var logicalAnimation in logicalAnimations) {
        var finAnimation = finModel.AnimationManager.AddAnimation();
        finAnimation.Name = logicalAnimation.Name;

        var headerIs = logicalAnimation.HeaderIndices;
        var partScales = logicalAnimation.PartFrameScales;
        var gdlHeaders = headerIs.Select(i => gdlAnimationHeaders[i]).ToArray();

        var partFrameCounts = new int[headerIs.Count];
        var partStartFrames = new int[headerIs.Count];
        for (var p = 0; p < headerIs.Count; ++p) {
          partFrameCounts[p] = gdlHeaders[p].FrameCount * partScales[p];
        }

        foreach (var gdlBone in gdlAnimationData.SkeletalSequencesByBone.Keys) {
          var allGdlSequencesForBone
              = gdlAnimationData.SkeletalSequencesByBone[gdlBone];
          for (var p = 0; p < headerIs.Count; ++p) {
            var seq = allGdlSequencesForBone[headerIs[p]];
            if (seq.Size > 0) {
              partFrameCounts[p] = Math.Max(
                  partFrameCounts[p],
                  seq.FrameCount * partScales[p]);
            }
          }
        }

        for (var p = 1; p < headerIs.Count; ++p) {
          partStartFrames[p] = partStartFrames[p - 1] + partFrameCounts[p - 1];
        }

        createdAnimations.Add(
            (gdlSkeleton, finAnimation, logicalAnimation, partStartFrames));

        var totalAnimationFrameCount = Math.Max(1, partFrameCounts.Sum());
        finAnimation.FrameCount = totalAnimationFrameCount;
        finAnimation.FrameRate = logicalAnimation.TargetFrameRate;
        finAnimation.UseLoopingInterpolation = logicalAnimation.Loop;

        foreach (var gdlBone in gdlAnimationData.SkeletalSequencesByBone.Keys) {
          var allGdlSequencesForBone
              = gdlAnimationData.SkeletalSequencesByBone[gdlBone];
          var gdlBoneSequencesForAnimation
              = headerIs.Select(i => allGdlSequencesForBone[i]).ToArray();

          if (gdlBoneSequencesForAnimation.All(s => s.Size == 0)) {
            continue;
          }

          var finBone = finBoneByGdlBone[gdlBone];
          var finBoneTracks = finAnimation.GetOrCreateBoneTracks(finBone);

          var localPosition = finBone.Transform.LocalTranslation;

          // From main.dol @ 0x0049CC (RAM 0x8000F42C): bit 15 selects XYZ
          // (0x0B27F4 / RAM 0x800BD254) vs ZYX (0x0B26F4 / RAM 0x800BD154).
          var usesXyzOrder = false;
          var hasRotationOrder = false;
          var hasMixedRotationOrder = false;
          foreach (var gdlSequence in gdlBoneSequencesForAnimation) {
            if (!gdlSequence.Type.HasFlag(gdl.schema.anim.SequenceType.ROTATION_X) &&
                !gdlSequence.Type.HasFlag(gdl.schema.anim.SequenceType.ROTATION_Y) &&
                !gdlSequence.Type.HasFlag(gdl.schema.anim.SequenceType.ROTATION_Z)) {
              continue;
            }

            var seqUsesXyzOrder = gdlSequence.Type.HasFlag(
                gdl.schema.anim.SequenceType.XYZ_ROTATION_ORDER);
            if (!hasRotationOrder) {
              usesXyzOrder = seqUsesXyzOrder;
              hasRotationOrder = true;
            } else if (usesXyzOrder != seqUsesXyzOrder) {
              hasMixedRotationOrder = true;
              break;
            }
          }

          var combinedRotationKeyframes = hasMixedRotationOrder
              ? finBoneTracks.UseCombinedQuaternionKeyframes(
                  totalAnimationFrameCount)
              : null;
          var rotationKeyframes = !hasMixedRotationOrder
              ? finBoneTracks.UseSeparateEulerRadiansKeyframes(
                  totalAnimationFrameCount)
              : null;
          if (rotationKeyframes != null) {
            rotationKeyframes.ConvertRadiansToQuaternionImpl = usesXyzOrder
                ? GdlRadiansUtil.CreateSkeletalXyzQuaternion
                : GdlRadiansUtil.CreateSkeletalZyxQuaternion;
          }
          var positionKeyframes = finBoneTracks.UseSeparateTranslationKeyframes(
              totalAnimationFrameCount);
          var scaleKeyframes
              = finBoneTracks.UseSeparateScaleKeyframes(
                  totalAnimationFrameCount);

          var startFrame = 0;

          for (var p = 0; p < gdlBoneSequencesForAnimation.Length; ++p) {
            var gdlSequence = gdlBoneSequencesForAnimation[p];
            var partScale = partScales[p];
            var header = gdlSequence.Header;

            var isReversed = header.Flags.GetBit(0);
            var seqUsesXyzOrder = gdlSequence.Type.HasFlag(
                gdl.schema.anim.SequenceType.XYZ_ROTATION_ORDER);

            for (var f = 0; f < gdlSequence.FrameCount; ++f) {
              var frame = startFrame +
                          (!isReversed
                              ? f
                              : (gdlSequence.FrameCount - 1 - f)) *
                          partScale;

              var rotationX = gdlSequence.RotationXs[f];
              var rotationY = gdlSequence.RotationYs[f];
              var rotationZ = gdlSequence.RotationZs[f];

              if (combinedRotationKeyframes != null) {
                if (rotationX != null ||
                    rotationY != null ||
                    rotationZ != null) {
                  combinedRotationKeyframes.SetKeyframe(
                      frame,
                      GdlRadiansUtil.CreateSkeletalQuaternion(
                          rotationX ?? 0,
                          rotationY ?? 0,
                          rotationZ ?? 0,
                          seqUsesXyzOrder));
                }
              } else {
                if (rotationX != null) {
                  rotationKeyframes!.SetKeyframe(0, frame, rotationX.Value);
                }

                if (rotationY != null) {
                  rotationKeyframes!.SetKeyframe(1, frame, rotationY.Value);
                }

                if (rotationZ != null) {
                  rotationKeyframes!.SetKeyframe(2, frame, rotationZ.Value);
                }
              }

              var positionX = gdlSequence.PositionXs[f];
              if (positionX != null) {
                // For some inexplicable reason, the meshes are mirrored.
                positionKeyframes.SetKeyframe(
                    0,
                    frame,
                    localPosition.X - positionX.Value);
              }

              var positionY = gdlSequence.PositionYs[f];
              if (positionY != null) {
                positionKeyframes.SetKeyframe(
                    1,
                    frame,
                    localPosition.Y +
                    positionY.Value);
              }

              var positionZ = gdlSequence.PositionZs[f];
              if (positionZ != null) {
                positionKeyframes.SetKeyframe(
                    2,
                    frame,
                    localPosition.Z + positionZ.Value);
              }

              var scaleX = gdlSequence.ScaleXs[f];
              if (scaleX != null) {
                scaleKeyframes.SetKeyframe(0, frame, scaleX.Value);
              }

              var scaleY = gdlSequence.ScaleYs[f];
              if (scaleY != null) {
                scaleKeyframes.SetKeyframe(1, frame, scaleY.Value);
              }

              var scaleZ = gdlSequence.ScaleZs[f];
              if (scaleZ != null) {
                scaleKeyframes.SetKeyframe(2, frame, scaleZ.Value);
              }
            }

            startFrame += partFrameCounts[p];
          }
        }
      }
    }

    var finSkin = finModel.Skin;
    var rootFinMeshByName = new Dictionary<string, IMesh>();
    foreach (var (definition, obj) in objects.ObjectDefinitions.Zip(
                 objects.RootObjects)) {
      if (rootObjectName != null && definition.Name != rootObjectName) {
        continue;
      }

      var (gdlNode, finBone)
          = gdlNodeAndFinBonesByMeshNamePart
            .FirstOrDefault(kvp => definition.Name.Contains(kvp.Key))
            .Value;

      // HACK: Weapon isn't attached to the hand otherwise
      if (finBone == null && definition.Name.StartsWith("WEAP_")) {
        finBone = weaponBone;
      }

      var finBoneWeights
          = finBone != null
              ? finSkin.GetOrCreateBoneWeights(VertexSpace.RELATIVE_TO_BONE,
                                               finBone)
              : null;

      MeshUtil.AddObjectMesh(finModel,
                             finBoneWeights,
                             Matrix4x4.Identity,
                             definition,
                             obj,
                             lazyFinMaterials,
                             (gdlNode?.MbFlags ?? default) | worldObjectMbFlags,
                             fileBundle.UseSubMeshes,
                             out var finRootMesh);

      rootFinMeshByName[finRootMesh.Name!] = finRootMesh;
    }

    if (fileBundle.IncludeMeshAnimations) {
      foreach (var (gdlSkeleton, finAnimation, logicalAnimation, partStartFrames)
               in createdAnimations) {
        foreach (var part in GdlCompositeAnimationTable
                     .ResolveObjectAnimationsForLogicalAnimation(
                         gdlSkeleton.Data,
                         logicalAnimation)) {
          var partScale = logicalAnimation.PartFrameScales[part.PartIndex];
          var startOffset = partStartFrames[part.PartIndex];
          AddObjectAnimationMeshTracks_(
              finAnimation,
              rootFinMeshByName,
              part.ObjectAnimation,
              part.MeshNamePrefix,
              startOffset,
              partScale);
        }
      }

      // If an ATree defines standalone ObjectAnimations without any parent
      // ATreeSequences, fall back to emitting them individually.
      foreach (var gdlSkeleton in anim.Atrees) {
        if (gdlSkeleton.Data.ATreeSequences.Length > 0) {
          continue;
        }

        foreach (var gdlObjectAnimation in gdlSkeleton.Data.ObjectAnimationHeader
                     .ObjectAnimations) {
          if (gdlObjectAnimation.FrameCount <= 0 ||
              !GdlCompositeAnimationTable.TrySplitObjectAnimationMeshName(
                  gdlObjectAnimation.Name,
                  out var meshNamePrefix,
                  out _,
                  out _)) {
            continue;
          }

          var finMeshAnimation = finModel.AnimationManager.AddAnimation();
          finMeshAnimation.Name = meshNamePrefix;
          finMeshAnimation.FrameCount = Math.Max(1, (int) gdlObjectAnimation.FrameCount);
          finMeshAnimation.FrameRate = 30;

          AddObjectAnimationMeshTracks_(
              finMeshAnimation,
              rootFinMeshByName,
              gdlObjectAnimation,
              meshNamePrefix,
              0,
              1);
        }
      }
    }

    return finModel;
  }

  private static void AddObjectAnimationMeshTracks_(
      IModelAnimation finAnimation,
      Dictionary<string, IMesh> rootFinMeshByName,
      ObjectAnimation gdlObjectAnimation,
      string meshNamePrefix,
      int startOffset,
      int partScale) {
    if (gdlObjectAnimation.FrameCount <= 0) {
      return;
    }

    var meshesWithPrefix
        = rootFinMeshByName
          .Where(kvp => kvp.Key.StartsWith($"{meshNamePrefix}F",
                                           StringComparison.Ordinal))
          .OrderBy(kvp => kvp.Key)
          .Select(kvp => kvp.Value)
          .GetEnumerator();

    IMeshTracks? previousMeshTracks = null;
    for (var f = gdlObjectAnimation.StartFrame;
         f < gdlObjectAnimation.FrameCount;
         ++f) {
      if (!meshesWithPrefix.MoveNext()) {
        break;
      }

      var finMesh = meshesWithPrefix.Current;
      finMesh.DefaultDisplayState = MeshDisplayState.HIDDEN;

      var frame = startOffset + f * partScale;
      var finMeshTracks = finAnimation.AddMeshTracks(finMesh);
      finMeshTracks.DisplayStates.Add(
          new Keyframe<MeshDisplayState>(frame, MeshDisplayState.VISIBLE));

      previousMeshTracks?.DisplayStates.Add(
          new Keyframe<MeshDisplayState>(frame, MeshDisplayState.HIDDEN));
      previousMeshTracks = finMeshTracks;
    }

    var endFrame = startOffset + gdlObjectAnimation.FrameCount * partScale;
    previousMeshTracks?.DisplayStates.Add(
        new Keyframe<MeshDisplayState>(endFrame, MeshDisplayState.HIDDEN));
    finAnimation.FrameCount = Math.Max(finAnimation.FrameCount, endFrame);
  }

  public static void SetFaceTowardsCamera(IBone bone, MbFlags mbFlags) {
    if (mbFlags.CheckFlag(MbFlags.YAW_ONLY_BILLBOARD)) {
      bone.AlwaysFaceTowardsCamera(FaceTowardsCameraType.YAW_ONLY,
                                   QuaternionUtil.CreateZyxRadians(
                                       -MathF.PI / 2,
                                       0,
                                       0));
    } else if (mbFlags.CheckFlag(MbFlags.YAW_AND_PITCH_BILLBOARD)) {
      bone.AlwaysFaceTowardsCamera(FaceTowardsCameraType.YAW_AND_PITCH);
    }
  }
}