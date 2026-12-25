using System.Numerics;

using fin.data.lazy;
using fin.io;
using fin.math.rotations;
using fin.model;
using fin.scene;
using fin.util.enumerables;

using sm64.LevelInfo;
using sm64.Scripts;

namespace sm64.api;

public sealed class Sm64LevelSceneFileBundle(
    IReadOnlyTreeFile levelManifestFile,
    IReadOnlyTreeDirectory extractedRoot,
    LevelId levelId,
    IReadOnlyList<IReadOnlyStandaloneFile> dependencyFiles)
    : ISceneFileBundle {
  public IReadOnlyTreeFile MainFile => levelManifestFile;
  public IReadOnlyTreeDirectory ExtractedRoot => extractedRoot;
  public LevelId LevelId => levelId;

  public IEnumerable<IReadOnlyStandaloneFile> Files
    => levelManifestFile.Yield().Concat(dependencyFiles);
}

public sealed class Sm64LevelSceneImporter : ISceneImporter<Sm64LevelSceneFileBundle> {
  public IScene Import(Sm64LevelSceneFileBundle levelModelFileBundle) {
    var sm64Level = Sm64LevelImporter.LoadLevel(levelModelFileBundle);

    var finScene = new SceneImpl {
        FileBundle = levelModelFileBundle,
        Files = levelModelFileBundle.Files.ToHashSet(),
    };

    var lazyModelDictionary =
        new LazyDictionary<(ushort modelId, uint animTable, int animIndex, byte? areaId),
            IModel?>(
            key => {
              var (sm64ModelId, animTable, animIndex, areaId) = key;
              if (!sm64Level.ModelIDs.TryGetValue(sm64ModelId,
                                                  out var sm64Model)) {
                return null;
              }

              if (animTable == 0 ||
                  sm64Model.DefaultAnimSource == (animTable, animIndex)) {
                return sm64Model.HighestLod2.Model;
              }

              if (Sm64IdleAnimationReader.TryReadIdlePose(
                      sm64Level.Memory,
                      animTable,
                      animIndex,
                      areaId ?? sm64Model.GeoAreaId,
                      sm64Model.AnimatedPartCount,
                      out var idlePose) &&
                  idlePose != null) {
                return sm64Model.RebuildWithIdlePose(sm64Level, idlePose)
                                .HighestLod2.Model;
              }

              return sm64Model.HighestLod2.Model;
            });

    foreach (var sm64Area in sm64Level.Areas) {
      AddAreaToScene_(
          finScene,
          lazyModelDictionary,
          sm64Level,
          sm64Area);
    }

    finScene.CreateDefaultLighting();

    return finScene;
  }

  private static void AddAreaToScene_(
      IScene finScene,
      LazyDictionary<(ushort modelId, uint animTable, int animIndex, byte? areaId), IModel?>
          lazyModelDictionary,
      Level sm64Level,
      Area sm64Area) {
    var finArea = finScene.AddArea();
    AddAreaModelToScene_(finArea, sm64Area);

    var objects =
        sm64Area.Objects.Concat(sm64Area.MacroObjects)
                .Concat(sm64Area.SpecialObjects)
                .ToArray();

    foreach (var obj in objects) {
      AddAreaObjectToScene_(finArea, lazyModelDictionary, sm64Level, sm64Area, obj);
    }
  }

  private static void AddAreaModelToScene_(ISceneArea finArea, Area sm64Area)
    => finArea.AddRootNode()
              .AddSceneModel(sm64Area.AreaModel.HighestLod2.Model);

  private static void AddAreaObjectToScene_(
      ISceneArea finArea,
      LazyDictionary<(ushort modelId, uint animTable, int animIndex, byte? areaId), IModel?>
          lazyModelDictionary,
      Level sm64Level,
      Area sm64Area,
      Object3D sm64Object) {
    var animTable = 0u;
    var animIndex = 0;
    if (sm64Level.ModelIDs.TryGetValue(sm64Object.ModelID, out var baseModel) &&
        baseModel.AnimatedPartCount > 0 &&
        Sm64IdleAnimationReader.TryGetAnimationSource(
            sm64Object,
            out var foundAnimTable,
            out var foundAnimIndex)) {
      animTable = foundAnimTable;
      animIndex = foundAnimIndex;
    }

    var finModel = lazyModelDictionary[
        (sm64Object.ModelID, animTable, animIndex, (byte?) sm64Area.AreaID)];
    if (finModel == null) {
      return;
    }

    var finObject = finArea.AddRootNode();
    finObject.AddSceneModel(finModel);
    finObject.SetPosition(sm64Object.xPos, sm64Object.yPos, sm64Object.zPos);

    // SM64 objects apply Euler rotations in Z -> X -> Y order (mtxf_rotate_zxy_and_translate).
    var rotationMatrix =
        Matrix4x4.CreateRotationZ(sm64Object.zRot * FinTrig.DEG_2_RAD) *
        Matrix4x4.CreateRotationX(sm64Object.xRot * FinTrig.DEG_2_RAD) *
        Matrix4x4.CreateRotationY(sm64Object.yRot * FinTrig.DEG_2_RAD);
    finObject.SetRotationRadians(
        Quaternion.CreateFromRotationMatrix(rotationMatrix).ToEulerRadians());

    var scale = 1f;
    var billboard = false;

    var scripts = sm64Object.ParseBehavior();
    foreach (var script in scripts) {
      if (script.Command == BehaviorCommand.SCALE) {
        var rawScale = BitLogic.BytesToInt(script.data, 2, 2);
        if (rawScale != 0) {
          scale = rawScale / 100f;
        }
      }

      if (script.Command == BehaviorCommand.billboard) {
        billboard = true;
      }
    }

    finObject.SetScale(scale, scale, scale);
    if (billboard) {
      ConfigureBillboard(finModel);
    }
  }

  /// <summary>
  ///   Binds unbound vertices to the root bone and configures yaw-only
  ///   billboarding so static props rotate toward the camera.
  /// </summary>
  public static void ConfigureBillboard(IModel finModel) {
    if (finModel.Skeleton.Root.FaceTowardsCameraType !=
        FaceTowardsCameraType.NONE) {
      return;
    }

    var rootBoneWeights = finModel.Skin.GetOrCreateBoneWeights(
        VertexSpace.RELATIVE_TO_BONE,
        finModel.Skeleton.Root);
    foreach (var vertex in finModel.Skin.Vertices) {
      if (vertex.BoneWeights == null) {
        vertex.SetBoneWeights(rootBoneWeights);
      }
    }

    finModel.Skeleton.Root.AlwaysFaceTowardsCamera(
        FaceTowardsCameraType.YAW_ONLY,
        QuaternionUtil.CreateZyxRadians(-MathF.PI / 2, 0, 0));
  }
}