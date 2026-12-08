using System.Numerics;

using fin.data.lazy;
using fin.io;
using fin.math.rotations;
using fin.model;
using fin.scene;
using fin.util.sets;

using sm64.LevelInfo;
using sm64.Scripts;

namespace sm64.api;

public sealed class Sm64LevelSceneFileBundle(
    IReadOnlyTreeFile sm64Rom,
    IReadOnlyTreeFile levelFile,
    LevelId levelId)
    : ISceneFileBundle {
  public IReadOnlyTreeFile MainFile => levelFile;

  public IReadOnlyTreeFile Sm64Rom => sm64Rom;
  public LevelId LevelId => levelId;
}

public sealed class Sm64LevelSceneImporter : ISceneImporter<Sm64LevelSceneFileBundle> {
  public IScene Import(Sm64LevelSceneFileBundle levelModelFileBundle) {
    var sm64Level = Sm64LevelImporter.LoadLevel(levelModelFileBundle);

    var finScene = new SceneImpl {
        FileBundle = levelModelFileBundle,
        Files = levelModelFileBundle.Sm64Rom.AsFileSet()
    };

    var lazyModelDictionary = new LazyDictionary<ushort, IModel?>(
        sm64ModelId => {
          if (sm64Level.ModelIDs.TryGetValue(sm64ModelId,
                                             out var sm64Model)) {
            return sm64Model.HighestLod2.Model;
          }

          return null;
        });

    foreach (var sm64Area in sm64Level.Areas) {
      AddAreaToScene_(
          finScene,
          lazyModelDictionary,
          sm64Area);
    }

    finScene.CreateDefaultLighting();

    return finScene;
  }

  private static void AddAreaToScene_(
      IScene finScene,
      LazyDictionary<ushort, IModel?> lazyModelDictionary,
      Area sm64Area) {
    var finArea = finScene.AddArea();
    AddAreaModelToScene_(finArea, sm64Area);

    var objects =
        sm64Area.Objects.Concat(sm64Area.MacroObjects)
                .Concat(sm64Area.SpecialObjects)
                .ToArray();

    foreach (var obj in objects) {
      AddAreaObjectToScene_(finArea, lazyModelDictionary, obj);
    }
  }

  private static void AddAreaModelToScene_(ISceneArea finArea, Area sm64Area)
    => finArea.AddRootNode()
              .AddSceneModel(sm64Area.AreaModel.HighestLod2.Model);

  private static void AddAreaObjectToScene_(
      ISceneArea finArea,
      LazyDictionary<ushort, IModel?> lazyModelDictionary,
      Object3D sm64Object) {
    var finModel = lazyModelDictionary[sm64Object.ModelID];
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
      finModel.Skeleton.Root.AlwaysFaceTowardsCamera(
          FaceTowardsCameraType.YAW_ONLY,
          QuaternionUtil.CreateZyxRadians(-MathF.PI / 2, 0, 0));
    }
  }
}