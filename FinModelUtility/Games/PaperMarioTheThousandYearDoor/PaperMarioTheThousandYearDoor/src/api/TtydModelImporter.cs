using System.Numerics;

using fin.animation.keyframes;
using fin.animation.types.quaternion;
using fin.animation.types.vector3;
using fin.data.dictionaries;
using fin.data.indexable;
using fin.data.lazy;
using fin.data.nodes;
using fin.data.queues;
using fin.io;
using fin.math.rotations;
using fin.math.transform;
using fin.model;
using fin.model.impl;
using fin.model.io;
using fin.model.io.importers;
using fin.model.util;
using fin.util.asserts;
using fin.util.enums;

using schema.binary;

using ttyd.schema.model;
using ttyd.schema.model.blocks;
using ttyd.schema.tpl;

namespace ttyd.api;

public sealed class TtydModelFileBundle
    : IModelFileBundle<TtydModelFileBundle, TtydModelImporter> {
  public required IReadOnlyTreeFile ModelFile { get; init; }
  public IReadOnlyTreeFile MainFile => this.ModelFile;
}

public sealed class TtydModelImporter
    : IModelImporter<TtydModelImporter, TtydModelFileBundle> {
  public IModel Import(TtydModelFileBundle fileBundle) {
    var modelFile = fileBundle.ModelFile;
    var ttydModel = modelFile.ReadNew<Model>(Endianness.BigEndian);

    Tpl? tpl = null;
    if (modelFile.AssertGetParent()
                 .TryToGetExistingFile($"{ttydModel.Header.TextureFileName}-",
                                       out var textureFile)) {
      tpl = textureFile.ReadNew<Tpl>(Endianness.BigEndian);
    }

    var ttydGroups = ttydModel.Groups;
    var ttydGroupTransforms = ttydModel.GroupTransforms;
    var ttydGroupToParent = new Dictionary<Group, Group>();

    var finModel = new ModelImpl {
        FileBundle = fileBundle,
        Files = new HashSet<IReadOnlyStandaloneFile>(
            textureFile != null ? [modelFile, textureFile] : [modelFile])
    };

    // Sets up materials
    var finTextureMap = new LazyDictionary<Sampler, ITexture>(sampler => {
      var ttydTextureIndex = sampler.TextureIndex;
      var ttydTexture = ttydModel.Textures[ttydTextureIndex];

      var tplTextureIndex = ttydTexture.TplTextureIndex;
      var tplTexture = tpl.AssertNonnull().Textures[tplTextureIndex];

      var finTexture
          = finModel.MaterialManager.CreateTexture(tplTexture.Image);
      finTexture.Name = ttydTexture.Name;

      var wrapFlags = sampler.WrapFlags;
      finTexture.WrapModeU = WrapModeUtil.FromMirrorAndRepeat(
          wrapFlags.CheckFlag(WrapFlags.MIRROR_S),
          wrapFlags.CheckFlag(WrapFlags.REPEAT_S));
      finTexture.WrapModeV = WrapModeUtil.FromMirrorAndRepeat(
          wrapFlags.CheckFlag(WrapFlags.MIRROR_T),
          wrapFlags.CheckFlag(WrapFlags.REPEAT_T));

      return finTexture;
    });
    var finMaterialMap
        = new LazyDictionary<(Sampler?, BlendMode, CullMode), IMaterial?>(tuple
            => {
          var (sampler, blendMode, cullMode) = tuple;
          if (sampler == null) {
            return null;
          }

          var finTexture = finTextureMap[sampler];
          var finMaterial
              = finModel.MaterialManager.AddTextureMaterial(finTexture);
          finMaterial.Name = $"texMap{sampler.TextureIndex}";
          finMaterial.CullingMode = cullMode switch {
              CullMode.BACK  => CullingMode.SHOW_FRONT_ONLY,
              CullMode.FRONT => CullingMode.SHOW_BACK_ONLY,
              CullMode.ALL   => CullingMode.SHOW_NEITHER,
              CullMode.NONE  => CullingMode.SHOW_BOTH,
          };

          return finMaterial;
        });


    // Adds bones/meshes
    var groupsAndBoneSets
        = new (Group, TtydTransformData<IReadOnlyBone, IReadOnlyBone>)
            [ttydGroups.Length];
    var groupBoneMeshTuples
        = new (Group, IReadOnlyBone, IMesh)[ttydGroups.Length];
    var groupTreeRoot = new TreeNode<Group>();

    var groupAndBoneQueue
        = new FinTuple3Queue<int, Group?, (IBone, IMesh?, TreeNode<Group>)>(
            (ttydGroups.Length - 1, null,
             (finModel.Skeleton.Root, null, groupTreeRoot)));
    while (groupAndBoneQueue.TryDequeue(
               out var ttydGroupIndex,
               out var ttydParentGroup,
               out var parentBoneMeshNodeTuple)) {
      var ttydGroup = ttydGroups[ttydGroupIndex];
      var (parentFinBone, parentFinMesh, parentTreeNode)
          = parentBoneMeshNodeTuple;

      var treeNode = new TreeNode<Group> { Value = ttydGroup };
      parentTreeNode.AddChild(treeNode);

      if (ttydParentGroup != null) {
        ttydGroupToParent[ttydGroup] = ttydParentGroup;
      }

      var transformData = TtydGroupTransformUtils.GetTransformData(
          ttydGroup,
          ttydGroupToParent,
          ttydGroupTransforms);

      IBone finBone;
      {
        if (transformData.IsJoint) {
          var jointData = transformData.JointData;

          var translationBone
              = parentFinBone.AddChild(
                  Matrix4x4.CreateTranslation(jointData.Translation));
          translationBone.Name = $"{ttydGroup.Name}_translation";

          var undoParentScaleBone = translationBone.AddChild(Vector3.Zero);
          undoParentScaleBone.Name = $"{ttydGroup.Name}_undoParentScale";
          undoParentScaleBone.Transform.SetScale(jointData.UndoParentScale);

          var rotation2Bone
              = undoParentScaleBone.AddChild(
                  Matrix4x4.CreateFromQuaternion(
                      jointData.Rotation2.CreateZyxRadians()));
          rotation2Bone.Name = $"{ttydGroup.Name}_rotation2";

          var rotation1Bone
              = rotation2Bone.AddChild(
                  Matrix4x4.CreateFromQuaternion(
                      jointData.Rotation1.CreateZyxRadians()));
          rotation1Bone.Name = $"{ttydGroup.Name}_rotation1";

          var scaleBone = rotation1Bone.AddChild(Vector3.Zero);
          scaleBone.Name = $"{ttydGroup.Name}_scale";
          scaleBone.Transform.SetScale(jointData.Scale);

          groupsAndBoneSets[ttydGroupIndex] = (
              ttydGroup, new TtydTransformData<IReadOnlyBone, IReadOnlyBone> {
                  IsJoint = true,
                  JointData
                      = new TtydTransformJointData<IReadOnlyBone, IReadOnlyBone> {
                          Translation = translationBone,
                          UndoParentScale = undoParentScaleBone,
                          Rotation1 = rotation1Bone,
                          Rotation2 = rotation2Bone,
                          Scale = scaleBone,
                      },
                  NonJointData = default,
              });
          finBone = scaleBone;
        } else {
          var nonJointData = transformData.NonJointData;

          var translationBone
              = parentFinBone.AddChild(
                  Matrix4x4.CreateTranslation(nonJointData.Translation));
          translationBone.Name = $"{ttydGroup.Name}_translation";

          var applyRotationCenterAndTranslationBone
              = translationBone.AddChild(
                  Matrix4x4.CreateTranslation(
                      nonJointData.ApplyRotationCenterAndTranslation));
          applyRotationCenterAndTranslationBone.Name
              = $"{ttydGroup.Name}_applyRotationCenterAndTranslation";

          var rotationBone
              = applyRotationCenterAndTranslationBone.AddChild(
                  Matrix4x4.CreateFromQuaternion(
                      nonJointData.Rotation.CreateZyxRadians()));
          rotationBone.Name = $"{ttydGroup.Name}_rotation";

          var undoRotationCenterBone = rotationBone.AddChild(
              Matrix4x4.CreateTranslation(nonJointData.UndoRotationCenter));
          undoRotationCenterBone.Name = $"{ttydGroup.Name}_undoRotationCenter";

          var applyScaleCenterAndTranslationBone
              = undoRotationCenterBone.AddChild(
                  Matrix4x4.CreateTranslation(
                      nonJointData.ApplyScaleCenterAndTranslation));
          applyScaleCenterAndTranslationBone.Name
              = $"{ttydGroup.Name}_applyRotationCenterAndTranslation";

          var scaleBone
              = applyScaleCenterAndTranslationBone.AddChild(Vector3.Zero);
          scaleBone.Name = $"{ttydGroup.Name}_scale";
          scaleBone.Transform.SetScale(nonJointData.Scale);

          var undoScaleCenterBone = scaleBone.AddChild(
              Matrix4x4.CreateTranslation(nonJointData.UndoScaleCenter));
          undoScaleCenterBone.Name = $"{ttydGroup.Name}_undoScaleCenter";

          groupsAndBoneSets[ttydGroupIndex] = (
              ttydGroup, new TtydTransformData<IReadOnlyBone, IReadOnlyBone> {
                  IsJoint = false,
                  JointData = default,
                  NonJointData
                      = new TtydTransformNonJointData<IReadOnlyBone,
                          IReadOnlyBone> {
                          Translation = translationBone,
                          ApplyRotationCenterAndTranslation
                              = applyRotationCenterAndTranslationBone,
                          Rotation = rotationBone,
                          UndoRotationCenter = undoRotationCenterBone,
                          ApplyScaleCenterAndTranslation
                              = applyScaleCenterAndTranslationBone,
                          Scale = scaleBone,
                          UndoScaleCenter = undoScaleCenterBone
                      },
              });
          finBone = undoScaleCenterBone;
        }
      }

      var finMesh = parentFinMesh?.AddSubMesh() ?? finModel.Skin.AddMesh();
      finMesh.Name = ttydGroup.Name;

      groupBoneMeshTuples[ttydGroupIndex] = (ttydGroup, finBone, finMesh);
      if (ttydGroup.NextGroupIndex != -1) {
        groupAndBoneQueue.Enqueue(
            (ttydGroup.NextGroupIndex, ttydParentGroup,
             (parentFinBone, parentFinMesh, parentTreeNode)));
      }

      if (ttydGroup.ChildGroupIndex != -1) {
        groupAndBoneQueue.Enqueue((ttydGroup.ChildGroupIndex, ttydGroup,
                                   (finBone, finMesh, treeNode)));
      }
    }

    // Sets up meshes
    var groupMeshesByVisibilityIndex
        = new IndexedSetDictionary<IReadOnlyMesh>();

    var allVertices = new IndexableSet<IReadOnlyVertex>();
    var verticesByPositionIndex = new ListDictionary<int, IReadOnlyVertex>();
    var verticesByNormalIndex = new ListDictionary<int, IReadOnlyVertex>();

    foreach (var (ttydGroup, finBone, finMesh) in groupBoneMeshTuples) {
      // Register visibility for every group—including parent groups without
      // geometry (SceneGraphObjectIndex == -1)—so child submeshes inherit
      // default visibility and visibility animation toggles (main.dol RAM
      // 0x8003c518..0x8003c854).
      var visibilityIndex = ttydGroup.VisibilityGroupIndex;
      groupMeshesByVisibilityIndex.Add(visibilityIndex, finMesh);
      finMesh.DefaultDisplayState = ttydModel.GroupVisibilities[visibilityIndex]
          ? MeshDisplayState.VISIBLE
          : MeshDisplayState.HIDDEN;

      if (ttydGroup.SceneGraphObjectIndex == -1) {
        continue;
      }

      var boneWeights = finModel.Skin.GetOrCreateBoneWeights(
          VertexSpace.RELATIVE_TO_BONE,
          finBone);

      var ttydSceneGraphObject = ttydModel.SceneGraphObjects[
          ttydGroup.SceneGraphObjectIndex];

      var objectColors = ttydModel.Colors.AsSpan(
          ttydSceneGraphObject.VertexColor.BaseIndex);
      var objectTexCoords = ttydModel.TexCoords.AsSpan(
          ttydSceneGraphObject.TexCoords[0].BaseIndex);

      var ttydMeshes = ttydModel.Meshes.AsSpan(
          ttydSceneGraphObject.MeshBaseIndex,
          ttydSceneGraphObject.MeshCount);
      foreach (var ttydMesh in ttydMeshes) {
        if (ttydMesh.PolygonBaseIndex == -1) {
          continue;
        }

        var sampler = ttydMesh.SamplerIndex != -1
            ? ttydModel.TextureMaps[ttydMesh.SamplerIndex]
            : null;

        var finMaterial = finMaterialMap[(sampler,
                                          ttydSceneGraphObject.BlendMode,
                                          ttydSceneGraphObject.CullMode)];

        var ttydPolygons
            = ttydModel.Polygons.AsSpan(ttydMesh.PolygonBaseIndex,
                                        ttydMesh.PolygonCount);
        foreach (var ttydPolygon in ttydPolygons) {
          var finVertices = new IVertex[ttydPolygon.VertexCount];
          for (var i = 0; i < ttydPolygon.VertexCount; i++) {
            var positionIndex
              = ttydSceneGraphObject.VertexPosition.BaseIndex +
                ttydModel.VertexIndices[
                  ttydMesh.VertexPositionBaseIndex +
                  ttydPolygon.VertexBaseIndex +
                  i];
            var normalIndex
              = ttydSceneGraphObject.VertexNormal.BaseIndex +
                ttydModel.NormalIndices[
                  ttydMesh.VertexNormalBaseIndex +
                  ttydPolygon.VertexBaseIndex +
                  i];

            var vertexPosition = ttydModel.Vertices[positionIndex];
            var vertexNormal = ttydModel.Normals[normalIndex];
            var vertexColor = objectColors[
                ttydModel.ColorIndices[
                    ttydMesh.VertexColorBaseIndex +
                    ttydPolygon.VertexBaseIndex +
                    i]];

            var finVertex = finModel.Skin.AddVertex(vertexPosition);
            finVertex.SetLocalNormal(vertexNormal);
            finVertex.SetColor(vertexColor);
            finVertex.SetBoneWeights(boneWeights);

            allVertices.Add(finVertex);
            verticesByPositionIndex.Add(positionIndex, finVertex);
            verticesByNormalIndex.Add(normalIndex, finVertex);

            if (ttydMesh.SamplerIndex != -1) {
              var vertexTexCoord = objectTexCoords[
                  ttydModel.TexCoordIndices.Length > 0
                      ? ttydModel.TexCoordIndices[
                          ttydMesh.VertexTexCoordBaseIndices[0] +
                          ttydPolygon.VertexBaseIndex +
                          i]
                      : i];
              finVertex.SetUv(vertexTexCoord);
            }

            finVertices[i] = finVertex;
          }

          var finPrimitive = finMesh.AddTriangleFan(finVertices);
          if (finMaterial != null) {
            finPrimitive.SetMaterial(finMaterial);
          }
        }
      }
    }

    // Sets up animations
    foreach (var ttydAnimation in ttydModel.Animations) {
      var ttydAnimationData = ttydAnimation.Data;
      if (ttydAnimationData == null) {
        continue;
      }

      var finAnimation = finModel.AnimationManager.AddAnimation();
      finAnimation.Name = ttydAnimation.Name;

      var baseInfo = Asserts.CastNonnull(ttydAnimationData.BaseInfos.First());

      // Single-pose animations (End == Start, e.g. End == 0) evaluate keyframe
      // 0 at Start (main.dol RAM 0x8003eebc..0x8003ef7c); animations with
      // Start > 0 play the [Start, End] window.
      var start = baseInfo.Start;
      var duration = Math.Max(0f, baseInfo.End - start);
      finAnimation.FrameCount = Math.Max(1, (int) MathF.Ceiling(duration));
      finAnimation.FrameRate = 60;
      finAnimation.UseLoopingInterpolation = baseInfo.Loop;

      var boneTrackDataByGroup
          = new Dictionary<Group, TtydTransformData<
              ICombinedVector3Keyframes<Keyframe<Vector3>>,
              ICombinedQuaternionKeyframes<Keyframe<Quaternion>>>>();
      foreach (var (group, transformData) in groupsAndBoneSets) {
        if (transformData.IsJoint) {
          var jointData = transformData.JointData;
          boneTrackDataByGroup[group] = new TtydTransformData<
              ICombinedVector3Keyframes<Keyframe<Vector3>>,
              ICombinedQuaternionKeyframes<Keyframe<Quaternion>>> {
              IsJoint = true,
              NonJointData = default,
              JointData
                  = new TtydTransformJointData<
                      ICombinedVector3Keyframes<Keyframe<Vector3>>,
                      ICombinedQuaternionKeyframes<Keyframe<Quaternion>>> {
                      Translation
                          = finAnimation
                            .GetOrCreateBoneTracks(jointData.Translation)
                            .UseCombinedTranslationKeyframes(),
                      UndoParentScale
                          = finAnimation
                            .GetOrCreateBoneTracks(jointData.UndoParentScale)
                            .UseCombinedScaleKeyframes(),
                      Rotation1 = finAnimation
                                  .GetOrCreateBoneTracks(jointData.Rotation1)
                                  .UseCombinedQuaternionKeyframes(),
                      Rotation2 = finAnimation
                                  .GetOrCreateBoneTracks(jointData.Rotation2)
                                  .UseCombinedQuaternionKeyframes(),
                      Scale = finAnimation
                              .GetOrCreateBoneTracks(jointData.Scale)
                              .UseCombinedScaleKeyframes(),
                  }
          };
        } else {
          var nonJointData = transformData.NonJointData;
          boneTrackDataByGroup[group] = new TtydTransformData<
              ICombinedVector3Keyframes<Keyframe<Vector3>>,
              ICombinedQuaternionKeyframes<Keyframe<Quaternion>>> {
              IsJoint = false,
              JointData = default,
              NonJointData
                  = new TtydTransformNonJointData<
                      ICombinedVector3Keyframes<Keyframe<Vector3>>,
                      ICombinedQuaternionKeyframes<Keyframe<Quaternion>>> {
                      Translation
                          = finAnimation
                            .GetOrCreateBoneTracks(nonJointData.Translation)
                            .UseCombinedTranslationKeyframes(),
                      ApplyRotationCenterAndTranslation
                          = finAnimation
                            .GetOrCreateBoneTracks(
                                nonJointData.ApplyRotationCenterAndTranslation)
                            .UseCombinedTranslationKeyframes(),
                      Rotation = finAnimation
                                 .GetOrCreateBoneTracks(nonJointData.Rotation)
                                 .UseCombinedQuaternionKeyframes(),
                      UndoRotationCenter
                          = finAnimation
                            .GetOrCreateBoneTracks(
                                nonJointData.UndoRotationCenter)
                            .UseCombinedTranslationKeyframes(),
                      ApplyScaleCenterAndTranslation
                          = finAnimation
                            .GetOrCreateBoneTracks(
                                nonJointData.ApplyScaleCenterAndTranslation)
                            .UseCombinedTranslationKeyframes(),
                      Scale = finAnimation
                              .GetOrCreateBoneTracks(nonJointData.Scale)
                              .UseCombinedScaleKeyframes(),
                      UndoScaleCenter
                          = finAnimation
                            .GetOrCreateBoneTracks(nonJointData.UndoScaleCenter)
                            .UseCombinedTranslationKeyframes(),
                  }
          };
        }
      }

      var groupMeshTracksByVisibilityIndex
          = new IndexedSetDictionary<IMeshTracks>();
      foreach (var (visibilityIndex, groupMeshes) in
               groupMeshesByVisibilityIndex) {
        foreach (var groupMesh in groupMeshes) {
          groupMeshTracksByVisibilityIndex.Add(
              visibilityIndex,
              finAnimation.AddMeshTracks(groupMesh));
        }
      }

      var keyframes
          = new TtydGroupTransformKeyframes(ttydModel.GroupTransforms,
                                            finAnimation.FrameCount,
                                            baseInfo.Loop,
                                            duration);

      foreach (var ttydKeyframe in ttydAnimationData.Keyframes) {
        var keyframe = ttydKeyframe.Time - start;

        var groupTransformDataDeltaCount
            = ttydKeyframe.GroupTransformDataDeltaCount;
        var groupTransformDataDeltas = groupTransformDataDeltaCount > 0
            ? ttydAnimationData.GroupTransformDataDeltas.AsSpan(
                (int) ttydKeyframe.GroupTransformDataDeltaBaseIndex,
                (int) groupTransformDataDeltaCount)
            : [];

        keyframes.AddDeltasForKeyframe(keyframe,
                                       groupTransformDataDeltas);

        // Sets up visibility animations
        var visibilityIndexAccumulator = 0;

        var visibilityGroupDeltaCount
            = ttydKeyframe.VisibilityGroupDeltaCount;
        if (visibilityGroupDeltaCount > 0) {
          var visibilityGroupDeltas
              = ttydAnimationData.VisibilityGroupDeltas.AsSpan(
                  (int) ttydKeyframe.VisibilityGroupDeltaBaseIndex,
                  (int) visibilityGroupDeltaCount);

          foreach (var visibilityGroupDelta in visibilityGroupDeltas) {
            Asserts.True(visibilityGroupDelta.Visible is 1 or -1);

            visibilityIndexAccumulator
                += visibilityGroupDelta.VisibilityGroupId;

            if (groupMeshTracksByVisibilityIndex.TryGetSet(
                    visibilityIndexAccumulator,
                    out var groupMeshTracksWithVisibilityIndex)) {
              foreach (var groupMeshTracks in
                       groupMeshTracksWithVisibilityIndex) {
                groupMeshTracks.DisplayStates.SetKeyframe(
                    keyframe,
                    visibilityGroupDelta.Visible == 1
                        ? MeshDisplayState.VISIBLE
                        : MeshDisplayState.HIDDEN);
              }
            }
          }
        }
      }

      // Sets up morph keyframes
      {
        var previousMorphTarget = finModel.AnimationManager.DefaultMorphTarget;

        if (ttydAnimationData.Keyframes.Sum(f => f.VertexPositionDeltaCount +
                                                 f.VertexNormalDeltaCount) > 0) {
          var morphTrack = finAnimation.UseMorphTrack();

          var vertexPositions = ttydModel.Vertices.ToArray();
          var vertexNormals = ttydModel.Normals.ToArray();
          foreach (var ttydKeyframe in ttydAnimationData.Keyframes) {
            var keyframe = ttydKeyframe.Time - start;

            var vertexPositionDeltaCount = ttydKeyframe.VertexPositionDeltaCount;
            var vertexNormalDeltaCount = ttydKeyframe.VertexNormalDeltaCount;
            if (vertexPositionDeltaCount == 0 && vertexNormalDeltaCount == 0) {
              morphTrack.Keyframes.Add(
                new Keyframe<IReadOnlyMorphTarget>(
                  keyframe,
                  previousMorphTarget));
            } else {
              var currentMorphTarget = previousMorphTarget.Clone();
              currentMorphTarget.Name = $"{finAnimation.Name}_morph_{keyframe}";

              previousMorphTarget = currentMorphTarget;

              morphTrack.Keyframes.Add(
                  new Keyframe<IReadOnlyMorphTarget>(
                      keyframe,
                      currentMorphTarget));

              if (vertexPositionDeltaCount > 0) {
                var vertexPositionDeltas =
                    ttydAnimationData.VertexPositionDeltas.AsSpan(
                        (int) ttydKeyframe.VertexPositionDeltaBaseIndex,
                        (int) vertexPositionDeltaCount);

                var positionVertexIndex = 0;

                foreach (var vertexPositionDelta in vertexPositionDeltas) {
                  positionVertexIndex += vertexPositionDelta.IndexDelta;

                  var currentVertexPosition
                    = vertexPositions[positionVertexIndex]
                      += vertexPositionDelta.CoordinateDeltas.AsVector3() / 16;

                  foreach (var positionVertex in verticesByPositionIndex[
                               positionVertexIndex]) {
                    currentMorphTarget.SetNewLocalPosition(
                        positionVertex,
                        currentVertexPosition);
                  }
                }
              }

              if (vertexNormalDeltaCount > 0) {
                var vertexNormalDeltas =
                    ttydAnimationData.VertexNormalDeltas.AsSpan(
                        (int) ttydKeyframe.VertexNormalDeltaBaseIndex,
                        (int) vertexNormalDeltaCount);

                var normalVertexIndex = 0;

                foreach (var vertexNormalDelta in vertexNormalDeltas) {
                  normalVertexIndex += vertexNormalDelta.IndexDelta;
                  var currentVertexNormal
                    = vertexNormals[normalVertexIndex]
                      += vertexNormalDelta.CoordinateDeltas.AsVector3() / 16;

                  foreach (var normalVertex in verticesByNormalIndex[
                               normalVertexIndex]) {
                    currentMorphTarget.SetNewLocalNormal(
                        normalVertex,
                        currentVertexNormal);
                  }
                }
              }
            }
          }
        }
      }

      var bakedSamples = keyframes.BakeTransformSamples();

      foreach (var (ttydGroup, boneTrackData) in boneTrackDataByGroup) {
        for (var s = 0; s < bakedSamples.SampleCount; ++s) {
          var frame = bakedSamples.GetFrame(s);
          var hasDiscontinuity = bakedSamples.HasDiscontinuity(s);
          var outTransform = TtydGroupTransformUtils.GetTransformData(
              ttydGroup,
              ttydGroupToParent,
              bakedSamples.OutFrames,
              s);
          var inTransform = hasDiscontinuity
              ? TtydGroupTransformUtils.GetTransformData(
                  ttydGroup,
                  ttydGroupToParent,
                  bakedSamples.InFrames,
                  s)
              : outTransform;

          if (boneTrackData.IsJoint) {
            var jointData = boneTrackData.JointData;
            var outJoint = outTransform.JointData;
            var inJoint = inTransform.JointData;

            SetKeyframe_(jointData.Translation,
                         frame,
                         inJoint.Translation,
                         outJoint.Translation);
            SetKeyframe_(jointData.UndoParentScale,
                         frame,
                         inJoint.UndoParentScale,
                         outJoint.UndoParentScale);
            SetKeyframe_(jointData.Rotation1,
                         frame,
                         inJoint.Rotation1.CreateZyxRadians(),
                         outJoint.Rotation1.CreateZyxRadians());
            SetKeyframe_(jointData.Rotation2,
                         frame,
                         inJoint.Rotation2.CreateZyxRadians(),
                         outJoint.Rotation2.CreateZyxRadians());
            SetKeyframe_(jointData.Scale,
                         frame,
                         inJoint.Scale,
                         outJoint.Scale);
          } else {
            var nonJointData = boneTrackData.NonJointData;
            var outNonJoint = outTransform.NonJointData;
            var inNonJoint = inTransform.NonJointData;

            SetKeyframe_(nonJointData.Translation,
                         frame,
                         inNonJoint.Translation,
                         outNonJoint.Translation);
            SetKeyframe_(nonJointData.ApplyRotationCenterAndTranslation,
                         frame,
                         inNonJoint.ApplyRotationCenterAndTranslation,
                         outNonJoint.ApplyRotationCenterAndTranslation);
            SetKeyframe_(nonJointData.Rotation,
                         frame,
                         inNonJoint.Rotation.CreateZyxRadians(),
                         outNonJoint.Rotation.CreateZyxRadians());
            SetKeyframe_(nonJointData.UndoRotationCenter,
                         frame,
                         inNonJoint.UndoRotationCenter,
                         outNonJoint.UndoRotationCenter);
            SetKeyframe_(nonJointData.ApplyScaleCenterAndTranslation,
                         frame,
                         inNonJoint.ApplyScaleCenterAndTranslation,
                         outNonJoint.ApplyScaleCenterAndTranslation);
            SetKeyframe_(nonJointData.Scale,
                         frame,
                         inNonJoint.Scale,
                         outNonJoint.Scale);
            SetKeyframe_(nonJointData.UndoScaleCenter,
                         frame,
                         inNonJoint.UndoScaleCenter,
                         outNonJoint.UndoScaleCenter);
          }
        }
      }
    }

    return finModel;
  }

  private static void SetKeyframe_<T>(
      IKeyframes<Keyframe<T>> keyframes,
      float frame,
      T valueIn,
      T valueOut) where T : IEquatable<T> {
    if (valueIn.Equals(valueOut)) {
      keyframes.SetKeyframe(frame, valueOut);
    } else {
      keyframes.Add(new Keyframe<T>(frame, valueIn, valueOut));
    }
  }
}