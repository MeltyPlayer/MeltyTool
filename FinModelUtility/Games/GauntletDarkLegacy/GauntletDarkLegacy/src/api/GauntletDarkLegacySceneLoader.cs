using System.Collections.Concurrent;
using System.Drawing;

using fin.data.lazy;
using fin.io;
using fin.math.rotations;
using fin.model;
using fin.scene;
using fin.ui.rendering.gl.scene;

using gdl.schema.worlds;


namespace gdl.api;

public sealed class GauntletDarkLegacySceneFileBundle : ISceneFileBundle {
  public required IReadOnlyTreeFile WorldsFile { get; init; }
  public required IReadOnlyTreeFile ObjectsFile { get; init; }
  public required IReadOnlyTreeFile AnimFile { get; init; }
  public required IReadOnlyTreeFile TexturesFile { get; init; }

  public required IReadOnlyTreeDirectory MonstersDirectory { get; init; }

  public IReadOnlyTreeFile MainFile => this.WorldsFile;
}

public sealed class GauntletDarkLegacySceneImporter
    : ISceneImporter<GauntletDarkLegacySceneFileBundle> {
  public IScene Import(GauntletDarkLegacySceneFileBundle fileBundle) {
    var finScene = new SceneImpl {
        FileBundle = fileBundle,
        Files = new HashSet<IReadOnlyStandaloneFile>([
            fileBundle.WorldsFile,
            fileBundle.ObjectsFile,
            fileBundle.AnimFile,
            fileBundle.TexturesFile,
        ])
    };

    var finArea = finScene.AddArea();
    finArea.CreateCustomSkyboxNode();
    finArea.BackgroundColor = Color.Black;

    var worlds = fileBundle.WorldsFile.ReadNew<Worlds>();

    var worldModelTask = Task.Run(
        () => new GauntletDarkLegacyWorldModelImporter().Import(
            new GauntletDarkLegacyWorldModelFileBundle {
                WorldsFile = fileBundle.WorldsFile,
                ObjectsFile = fileBundle.ObjectsFile,
                AnimFile = fileBundle.AnimFile,
                TexturesFile = fileBundle.TexturesFile
            },
            worlds));

    var monstersDirectory = fileBundle.MonstersDirectory;
    var monsterBundles = new List<(string description,
        GauntletDarkLegacyModelFileBundle bundle)>();
    var seenDescriptions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    foreach (var itemInstance in worlds.ItemInstances) {
      var description =
          worlds.ItemInstanceInfos[itemInstance.InstanceIndex].Description;
      if (!seenDescriptions.Add(description)) {
        continue;
      }

      if (monstersDirectory.TryToGetExistingSubdir(
              description,
              out var monsterDirectory) &&
          monsterDirectory.TryToGetExistingFile(
              "objects.ngc",
              out var objectsFile) &&
          monsterDirectory.TryToGetExistingFile(
              "ANIM.PS2",
              out var animFile) &&
          monsterDirectory.TryToGetExistingFile(
              "textures.ngc",
              out var texturesFile)) {
        monsterBundles.Add((description, new GauntletDarkLegacyModelFileBundle {
            ObjectsFile = objectsFile,
            AnimFile = animFile,
            TexturesFile = texturesFile,
            IncludeMeshAnimations = false,
        }));
      }
    }

    var modelsByDescription = new ConcurrentDictionary<string, IReadOnlyModel>(
        StringComparer.OrdinalIgnoreCase);
    Parallel.ForEach(
        monsterBundles,
        monsterBundle => {
          modelsByDescription[monsterBundle.description] =
              new GauntletDarkLegacyModelImporter().Import(
                  monsterBundle.bundle);
        });

    var mapNode = finArea.AddRootNode();
    mapNode.AddComponent(
        new SimpleModelRenderComponent(worldModelTask.GetAwaiter().GetResult()));

    var componentsByDescription =
        new Dictionary<string, SimpleModelRenderComponent>(
            modelsByDescription.Count,
            StringComparer.OrdinalIgnoreCase);
    foreach (var (description, model) in modelsByDescription) {
      componentsByDescription[description] = new SimpleModelRenderComponent(model);
    }

    foreach (var itemInstance in worlds.ItemInstances) {
      var itemInstanceInfo =
          worlds.ItemInstanceInfos[itemInstance.InstanceIndex];

      if (componentsByDescription.TryGetValue(itemInstanceInfo.Description,
                                              out var component)) {
        var itemNode = finArea.AddRootNode();
        itemNode.Name = itemInstanceInfo.Description;

        itemNode.SetPosition(itemInstance.Position with {
            X = -itemInstance.Position.X,
        });

        var rotationRadians = GdlRadiansUtil
                              .CreateQuaternion(itemInstance.Rotation)
                              .ToEulerRadians();
        itemNode.SetRotationRadians(rotationRadians);

        itemNode.AddComponent(component);
      }
    }

    return finScene;
  }
}