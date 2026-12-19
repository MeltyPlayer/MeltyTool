using System.Collections.Concurrent;
using System.Drawing;
using System.IO.Compression;
using System.Numerics;
using System.Xml;

using fin.color;
using fin.data.queues;
using fin.io;
using fin.math.matrix.four;
using fin.model;
using fin.model.util;
using fin.scene;
using fin.util.sets;

using modl.api;
using modl.schema.anim;
using modl.schema.modl;
using modl.schema.modl.common;
using modl.schema.terrain;


namespace modl.schema.xml;

public interface IBwObject {
  string Id { get; }
  string? ModelName { get; set; }
}

public sealed class LevelObject : IBwObject {
  public required string Id { get; init; }
  public string? ModelName { get; set; }

  public IReadOnlyFinMatrix4x4? Matrix { get; set; }

  public LinkedList<string> Children { get; } = [];

  public string? NextLinkId { get; set; } = null;
  public Vector3 LinkOffset { get; set; }
  public bool? StickToFloor { get; set; } = null;

  public void AddChild(string child) {
    if (child == "0") {
      return;
    }

    this.Children.AddLast(child);
  }
}

public sealed class SkydomeObject : IBwObject {
  public required string Id { get; init; }
  public string? ModelName { get; set; }
}

public sealed class LevelXmlParser {
  public IScene Parse(BwSceneFileBundle bwSceneFileBundle) {
    var mainXmlFile = bwSceneFileBundle.MainXmlFile;
    var gameVersion = bwSceneFileBundle.GameVersion;

    var files = mainXmlFile.AsFileSet();
    var scene = new SceneImpl {
        FileBundle = bwSceneFileBundle,
        Files = files
    };
    var sceneArea = scene.AddArea();

    var mainXml = new XmlDocument();
    mainXml.LoadXml(mainXmlFile.ReadAllText());

    var mainXmlDirectory = mainXmlFile.AssertGetParent();

    var levelfilesTag = mainXml["levelfiles"];

    var levelFilename =
        levelfilesTag["level"]["objectfiles"]["file"].GetAttribute("name");
    var levelXmlFile = mainXmlDirectory.AssertGetExistingFile(levelFilename);
    files.Add(levelXmlFile);

    var objectTags = this.ReadLevelXmlObjectTags_(levelXmlFile, gameVersion);

    this.ParseLightingAndLightScale_(
        scene,
        objectTags,
        out var terrainLightScale);

    var objectMap = this.ParseObjectMap_(objectTags);

    var texrFileLookup = new TexrFileLookup();

    var terrainFilename =
        levelfilesTag["terrain"]["file"].GetAttribute("name");
    var outFile = mainXmlDirectory.AssertGetExistingFile(terrainFilename);
    files.Add(outFile);

    // Import terrain concurrently with level .modl objects; only add to sceneArea after both finish.
    var terrainTask = Task.Run(() => {
      var terrainModel = new OutModelImporter().ImportModelWithLookup(
          new OutModelFileBundle {
              GameVersion = bwSceneFileBundle.GameVersion,
              OutFile = outFile
          },
          outFile,
          bwSceneFileBundle.GameVersion,
          out var terrain,
          terrainLightScale,
          texrFileLookup);
      return (terrainModel, terrain);
    });

    this.AddObjects_(files,
                     sceneArea,
                     levelXmlFile,
                     gameVersion,
                     terrainTask,
                     objectMap,
                     texrFileLookup);

    return scene;
  }

  // TODO: Properly parse this into a structure, don't handle the raw XML
  private XmlNode[] ReadLevelXmlObjectTags_(
      IReadOnlyTreeFile levelXmlFile,
      GameVersion gameVersion) {
    Stream levelXmlStream;
    if (gameVersion == GameVersion.BW2) {
      using var gZipStream =
          new GZipStream(levelXmlFile.OpenRead(),
                         CompressionMode.Decompress);

      levelXmlStream = new MemoryStream();
      gZipStream.CopyTo(levelXmlStream);
      levelXmlStream.Position = 0;
    } else {
      levelXmlStream = levelXmlFile.OpenRead();
    }

    using var levelXmlReader = new StreamReader(levelXmlStream);
    var levelXml = new XmlDocument();
    levelXml.LoadXml(levelXmlReader.ReadToEnd());

    var instances = levelXml["Instances"];

    var objectTags = instances.GetElementsByTagName("Object");
    return objectTags.Cast<XmlNode>().ToArray();
  }

  private void ParseLightingAndLightScale_(
      IScene scene,
      XmlNode[] objectTags,
      out float terrainLightScale) {
    terrainLightScale = 1;

    foreach (var objectTag in objectTags) {
      var objectType = objectTag.Attributes["type"].Value;

      if (objectType == "cRenderParams") {
        // TODO: Handle fog color

        // mTerrainLightScale is registered in cRenderParams at DOL file 0x24DC74
        // (RAM 0x80250C74) and initialized to 0.5f at file 0x0174C8 (RAM 0x8001A4C8),
        // pre-baked into terrain vertex colors in the .out file rather than read at runtime.
        terrainLightScale =
            float.Parse(objectTag.GetAttributeValue("mTerrainLightScale"));

        // mSunAmbientColor (cRenderParams +0x80, descriptor at file 0x24D7F8 / RAM 0x802507F8)
        // is passed directly to GXSetChanAmbColor (file 0x06EA58..0x06EA78 / RAM 0x80071A58
        // -> 0x801CAA80 -> file 0x161698 / RAM 0x80164698), using RGB and ignoring alpha.
        var lighting = scene.CreateLighting();
        lighting.AmbientLightColor =
            objectTag.GetAttributeLightColor("mSunAmbientColor");

        // Sun & anti-sun light setup in main.dol:
        // - cRenderParams field table: file 0x24D5C0..0x24DCBC (RAM 0x802505C0..0x80250CBC)
        // - Sun vector calculation:    file 0x0177C0..0x0178D8 (RAM 0x8001A7C0..0x8001A8D8)
        // - Anti-sun vector calc:      file 0x0178DC..0x017A64 (RAM 0x8001A8DC..0x8001AA64)
        // - Light color/vec upload:    file 0x017B94..0x017CE0 (RAM 0x8001AB94..0x8001ACE0)
        // - GXInitLightPos/Color:      file 0x1BA648..0x1BA728 (RAM 0x801BD648..0x801BD728)
        // Rotation and elevation are already in radians. The game computes the Y-up
        // light ray direction directly:
        //   dir = normalize(sin(rot) * cos(-elev), sin(-elev), cos(rot) * cos(-elev))
        // When sending the directional light to GXInitLightPos (file 0x1BA6B4..0x1BA6F8),
        // it negates dir to place the light in the sky; Fin's LINE lights already negate
        // light.normal in the shader, so SetNormal receives dir directly.
        var sunRotationRadians =
            float.Parse(objectTag.GetAttributeValue("mSunRotation"));
        var sunElevationRadians =
            float.Parse(objectTag.GetAttributeValue("mSunElevation"));
        var sunDirection =
            ComputeLightRayDirection_(sunRotationRadians, sunElevationRadians);
        {
          var sunLight = lighting.CreateLight();
          sunLight.SetColor(
              objectTag.GetAttributeLightColor("mSunDirectionalColor"));
          sunLight.SetNormal(sunDirection);
        }

        // At file 0x0178DC..0x017954 (RAM 0x8001A8DC..0x8001A954), if both
        // mAntiSunRotation and mAntiSunElevation are 0, anti-sun defaults to -sunDir.
        var antiSunRotationRadians =
            float.Parse(objectTag.GetAttributeValue("mAntiSunRotation"));
        var antiSunElevationRadians =
            float.Parse(objectTag.GetAttributeValue("mAntiSunElevation"));
        var antiSunDirection =
            antiSunRotationRadians == 0f && antiSunElevationRadians == 0f
                ? -sunDirection
                : ComputeLightRayDirection_(antiSunRotationRadians,
                                            antiSunElevationRadians);
        {
          var antiSunLight = lighting.CreateLight();
          antiSunLight.SetColor(
              objectTag.GetAttributeLightColor("mAntiSunDirectionalColor"));
          antiSunLight.SetNormal(antiSunDirection);
        }
      }
    }
  }

  private IDictionary<string, IBwObject> ParseObjectMap_(
      XmlNode[] objectTags) {
    var objectsById = new Dictionary<string, IBwObject>();
    var types = new HashSet<string>();

    foreach (var objectTag in objectTags) {
      LevelObject? node = null;

      var objectType = objectTag.Attributes["type"].Value;
      types.Add(objectType);

      if (objectType == "cRenderParams") {
        var skydomeId = objectTag.GetAttributeValue("mpWorldSkydome");
        if (objectsById.TryGetValue(skydomeId, out var skydomeModelObject)) {
          var skydomeModelName = skydomeModelObject.ModelName;
          objectsById[skydomeId] = new SkydomeObject {
              Id = skydomeId, ModelName = skydomeModelName,
          };
        }

        continue;
      }

      var isUsefulNode = false;

      var objId = objectTag.Attributes["id"].Value;
      foreach (var childTag in objectTag.Children()) {
        var childNameAttribute = childTag.Attributes["name"]?.Value;

        switch (childTag.Name) {
          case "Attribute": {
            if (childNameAttribute is "mMatrix" or "Mat") {
              var floats = new float[16];
              var floatsText = childTag["Item"].InnerText;

              var currentIndex = 0;
              for (var fI = 0; fI < floats.Length; ++fI) {
                var nextCommaIndex = floatsText.IndexOf(',', currentIndex);

                var subText =
                    nextCommaIndex > 0
                        ? floatsText.Substring(currentIndex,
                                               nextCommaIndex - currentIndex)
                        : floatsText[currentIndex..];
                floats[fI] = float.Parse(subText);

                currentIndex = nextCommaIndex + 1;
              }

              isUsefulNode = true;
              node ??= new LevelObject {Id = objId};
              node.Matrix = new FinMatrix4x4(floats.AsSpan());
            } else if (childNameAttribute is "LinkOffset") {
              var parts = childTag["Item"].InnerText.Split(',');
              node ??= new LevelObject {Id = objId};
              node.LinkOffset = new Vector3(
                  float.Parse(parts[0]),
                  float.Parse(parts[1]),
                  float.Parse(parts[2]));
            } else if (objectType is "cNodeHierarchyResource" &&
                       childNameAttribute is "mName") {
              isUsefulNode = true;
              node ??= new LevelObject {Id = objId};
              node.ModelName = childTag["Item"].InnerText;
            }

            break;
          }
          case "Enum": {
            if (childNameAttribute is "mStickToFloor") {
              node ??= new LevelObject {Id = objId};
              node.StickToFloor = childTag["Item"].InnerText == "eTrue";
            }

            break;
          }
          case "Pointer": {
            if (childNameAttribute is "mBase") {
              isUsefulNode = true;
              node ??= new LevelObject {Id = objId};
              node.AddChild(childTag["Item"].InnerText);
            }

            if (childNameAttribute is "NextLinkObject") {
              var nextLinkId = childTag["Item"].InnerText;
              if (nextLinkId != "0") {
                node ??= new LevelObject {Id = objId};
                node.NextLinkId = nextLinkId;
              }
            }

            break;
          }
          case "Resource": {
            if (childNameAttribute is "mModel"
                                      or "mBAN_Model"
                                      or "Model"
                                      or "model") {
              isUsefulNode = true;
              node ??= new LevelObject {Id = objId};
              node.AddChild(childTag["Item"].InnerText);
            } else if (childNameAttribute is "Element") {
              isUsefulNode = true;
              node ??= new LevelObject {Id = objId};
              var itemNodes = childTag.ChildNodes;
              for (var itemI = 0; itemI < itemNodes.Count; ++itemI) {
                node.AddChild(itemNodes[itemI].InnerText);
              }
            }

            break;
          }
        }
      }

      if (isUsefulNode) {
        objectsById[objId] = node;
      }
    }

    var ids = objectsById.Keys.Select(ulong.Parse).ToList();
    ids.Sort();

    return objectsById;
  }

  private void AddObjects_(
      ISet<IReadOnlyStandaloneFile> files,
      ISceneArea sceneArea,
      IReadOnlyTreeFile levelXmlFile,
      GameVersion gameVersion,
      Task<(IModel terrainModel, IBwTerrain bwTerrain)> terrainTask,
      IDictionary<string, IBwObject> objectMap,
      TexrFileLookup texrFileLookup) {
    var parentDir = levelXmlFile.AssertGetParent();
    var levelDirectory =
        parentDir.GetExistingSubdirs()
                 .Single(
                     subdir => subdir.FullPath.StartsWith(
                         levelXmlFile.FullNameWithoutExtension[..^4]));
    var modelFiles = levelDirectory
                     .GetExistingFiles()
                     .Where(file => file.Name.EndsWith(".modl"))
                     .ToArray();
    var animationFiles = levelDirectory
                         .GetExistingFiles()
                         .Where(file => file.Name.EndsWith(".anim"))
                         .ToArray();

    var fvAnimFiles =
        animationFiles.Where(
                          animFile =>
                              animFile.NameWithoutExtension.StartsWith("FV"))
                      .ToArray();
    var fgAnimFiles =
        animationFiles.Where(
                          animFile =>
                              animFile.NameWithoutExtension.StartsWith("FG"))
                      .ToArray();

    var modlReader = new ModlModelImporter();
    var animCache = new ConcurrentDictionary<IReadOnlyTreeFile, Lazy<IAnim>>();

    var modelMap = new ConcurrentDictionary<string, IModel>();
    var modelBoundsMap = new ConcurrentDictionary<string, BwBoundingBox>();
    Parallel.ForEach(
        modelFiles,
        (modelFile, _) => {
          var modelId = modelFile.NameWithoutExtension.ToString();

          IList<IReadOnlyTreeFile>? animFiles = null;
          if (gameVersion == GameVersion.BW1) {
            if (modelId.Length == 4 && modelId.EndsWith("VET")) {
              var firstTwoCharactersInModelId = modelId[..2];
              animFiles = [
                  .. fvAnimFiles,
                  .. animationFiles.Where(file => file.Name.StartsWith(
                                              firstTwoCharactersInModelId))
              ];
            } else if (modelId.Length == 6 && modelId.EndsWith("GRUNT")) {
              var firstTwoCharactersInModelId = modelId[..2];
              animFiles = [
                  .. fgAnimFiles,
                  .. animationFiles.Where(file => file.Name.StartsWith(
                                              firstTwoCharactersInModelId))
              ];
            }
          }

          modelMap[modelId] = modlReader.ImportWithCaches(
              null,
              modelFile,
              animFiles,
              gameVersion,
              texrFileLookup,
              animCache,
              out var bwModel);
          if (bwModel.Nodes.Count > 0) {
            modelBoundsMap[modelId] = bwModel.Nodes[0].BoundingBox;
          }
        });

    var (terrainModel, bwTerrain) = terrainTask.GetAwaiter().GetResult();
    sceneArea.AddRootNode().AddSceneModel(terrainModel);

    files.Add(modelMap.Values.SelectMany(m => m.Files));

    var resolvedMatrices = new Dictionary<string, IReadOnlyFinMatrix4x4>();
    var resolvingIds = new HashSet<string>();

    foreach (var obj in objectMap.Values) {
      switch (obj) {
        case SkydomeObject skyboxObj: {
          if (skyboxObj.ModelName != null) {
            sceneArea.BackgroundColor = Color.Black;

            var skydomeModel = modelMap[skyboxObj.ModelName];
            skydomeModel.DisableDepthOnAllMaterials();

            var skydomeObject = sceneArea.CreateCustomSkyboxNode();
            skydomeObject.AddSceneModel(skydomeModel);
            skydomeObject.SetScale(10f, 10f, 10f);
            skydomeObject.Rotation.SetDegrees(90, 0, 0);
          }

          break;
        }
        case LevelObject levelObj: {
          var rootMatrix = ResolveLevelObjectMatrix_(
              levelObj,
              objectMap,
              bwTerrain,
              modelBoundsMap,
              resolvedMatrices,
              resolvingIds);
          if (rootMatrix == null) {
            continue;
          }

          var childIdQueue =
              new FinTuple2Queue<string, IReadOnlyFinMatrix4x4>(
                  levelObj.Children.Select(child => (child, rootMatrix)));
          while (childIdQueue.TryDequeue(out var childId,
                                         out var parentMatrix)) {
            objectMap.TryGetValue(childId, out var genericChild);
            var child = genericChild as LevelObject;
            if (child == null) {
              continue;
            }

            IReadOnlyFinMatrix4x4 childMatrix;
            if (child.Matrix == null) {
              childMatrix = parentMatrix;
            } else {
              childMatrix = parentMatrix.CloneAndMultiply(child.Matrix);
            }

            if (child.ModelName != null) {
              var sceneObject = sceneArea.AddRootNode();

              childMatrix.Decompose(out var translation,
                                    out var rotation,
                                    out var scale);

              sceneObject.SetPosition(translation);
              sceneObject.Rotation.SetQuaternion(rotation);
              sceneObject.SetScale(scale.X, scale.Y, scale.Z);

              sceneObject.AddSceneModel(modelMap[child.ModelName]);
            }

            childIdQueue.Enqueue(
                child.Children.Select(grandchild => (grandchild, childMatrix)));
          }

          break;
        }
      }
    }
  }

  private static Vector3 ComputeLightRayDirection_(
      float rotationRadians,
      float elevationRadians) {
    // DOL file 0x0177C0..0x0178D8 (RAM 0x8001A7C0..0x8001A8D8)
    var cosNegElev = MathF.Cos(-elevationRadians);
    var dir = new Vector3(
        MathF.Sin(rotationRadians) * cosNegElev,
        MathF.Sin(-elevationRadians),
        MathF.Cos(rotationRadians) * cosNegElev);
    var len = dir.Length();
    return len > 1e-6f ? dir / len : Vector3.Zero;
  }

  private static BwBoundingBox? GetRootModelBounds_(
      LevelObject levelObj,
      IDictionary<string, IBwObject> objectMap,
      IDictionary<string, BwBoundingBox> modelBoundsMap) {
    var queue = new Queue<string>(levelObj.Children);
    var visited = new HashSet<string>();
    while (queue.Count > 0) {
      var id = queue.Dequeue();
      if (!visited.Add(id) ||
          !objectMap.TryGetValue(id, out var genericChild) ||
          genericChild is not LevelObject child) {
        continue;
      }

      if (child.ModelName != null &&
          modelBoundsMap.TryGetValue(child.ModelName, out var bounds)) {
        return bounds;
      }

      foreach (var grandchild in child.Children) {
        queue.Enqueue(grandchild);
      }
    }

    return null;
  }

  private static IReadOnlyFinMatrix4x4? ResolveLevelObjectMatrix_(
      LevelObject levelObj,
      IDictionary<string, IBwObject> objectMap,
      IBwTerrain bwTerrain,
      IDictionary<string, BwBoundingBox> modelBoundsMap,
      IDictionary<string, IReadOnlyFinMatrix4x4> resolvedMatrices,
      ISet<string> resolvingIds) {
    if (resolvedMatrices.TryGetValue(levelObj.Id, out var cached)) {
      return cached;
    }

    if (levelObj.Matrix == null) {
      return null;
    }

    var mat = levelObj.Matrix.Impl;

    // cDestroyableObject::Init runs mStickToFloor first (DOL file 0x0489AC..0x0489D0,
    // RAM 0x8004B9AC..0x8004B9D0), then waits for NextLinkObject to finish both
    // mStickToFloor and its own link before snapping via 0x8004C2D0 (file 0x048B90..0x048C78,
    // RAM 0x8004BB90..0x8004BC78).
    if (levelObj.StickToFloor != false) {
      mat.M42 += bwTerrain.Heightmap.GetHeightAtPosition(mat.M41, mat.M43);
    }

    if (levelObj.NextLinkId != null &&
        objectMap.TryGetValue(levelObj.NextLinkId, out var nextGeneric) &&
        nextGeneric is LevelObject nextObj &&
        resolvingIds.Add(levelObj.Id)) {
      try {
        if (!resolvingIds.Contains(nextObj.Id)) {
          var nextResolved = ResolveLevelObjectMatrix_(
              nextObj,
              objectMap,
              bwTerrain,
              modelBoundsMap,
              resolvedMatrices,
              resolvingIds);
          if (nextResolved != null) {
            var thisBounds = GetRootModelBounds_(levelObj, objectMap, modelBoundsMap);
            var nextBounds = GetRootModelBounds_(nextObj, objectMap, modelBoundsMap);
            mat = ComputeLinkedMatrix_(mat,
                                       nextResolved.Impl,
                                       thisBounds,
                                       nextBounds,
                                       levelObj.LinkOffset);
          }
        }
      } finally {
        resolvingIds.Remove(levelObj.Id);
      }
    }

    var resolved = new FinMatrix4x4(mat);
    resolvedMatrices[levelObj.Id] = resolved;
    return resolved;
  }

  private static Matrix4x4 ComputeLinkedMatrix_(
      Matrix4x4 thisMat,
      Matrix4x4 nextMat,
      BwBoundingBox? thisBounds,
      BwBoundingBox? nextBounds,
      Vector3 linkOffset) {
    // Link snapping in cDestroyableObject: DOL file 0x0492D0..0x049908 (RAM 0x8004C2D0..0x8004C908)
    var nextRight = new Vector3(nextMat.M11, nextMat.M12, nextMat.M13);
    var nextUp = new Vector3(nextMat.M21, nextMat.M22, nextMat.M23);
    var nextFwd = new Vector3(nextMat.M31, nextMat.M32, nextMat.M33);
    var nextPos = new Vector3(nextMat.M41, nextMat.M42, nextMat.M43);

    var thisFwd = new Vector3(thisMat.M31, thisMat.M32, thisMat.M33);
    var thisPos = new Vector3(thisMat.M41, thisMat.M42, thisMat.M43);

    // 1. Snap orientation to 0, 90, 180, or 270 degrees relative to nextMat
    // (DOL file 0x049304..0x049568 / RAM 0x8004C304..0x8004C568).
    var rotDotFwd = Vector3.Dot(thisFwd, nextFwd);
    var rotDotRight = Vector3.Dot(thisFwd, nextRight);
    int snappedRotDeg;
    if (MathF.Abs(rotDotFwd) >= MathF.Abs(rotDotRight)) {
      snappedRotDeg = rotDotFwd >= 0f ? 0 : 180;
    } else {
      snappedRotDeg = rotDotRight >= 0f ? 90 : 270;
    }

    var (newRight, newFwd) = snappedRotDeg switch {
        0   => (nextRight, nextFwd),
        90  => (-nextFwd, nextRight),
        180 => (-nextRight, -nextFwd),
        270 => (nextFwd, -nextRight),
        _   => throw new InvalidOperationException(),
    };

    // 2. Snap position flush against nextMat's model bounds along the dominant XZ link direction,
    // plus LinkOffset in nextMat's basis (DOL file 0x049568..0x049908 / RAM 0x8004C568..0x8004C908).
    var deltaXZ = new Vector3(nextPos.X - thisPos.X, 0f, nextPos.Z - thisPos.Z);
    var deltaLenSq = deltaXZ.LengthSquared();
    if (deltaLenSq > 0f) {
      deltaXZ /= MathF.Sqrt(deltaLenSq);
    }

    var dirDotFwd = Vector3.Dot(deltaXZ, nextFwd);
    var dirDotRight = Vector3.Dot(deltaXZ, nextRight);
    int snappedDirDeg;
    if (MathF.Abs(dirDotFwd) >= MathF.Abs(dirDotRight)) {
      snappedDirDeg = dirDotFwd >= 0f ? 0 : 180;
    } else {
      snappedDirDeg = dirDotRight >= 0f ? 90 : 270;
    }

    var relAngleDeg = (snappedDirDeg - snappedRotDeg + 360) % 360;
    var thisHalfBound = thisBounds == null
        ? 0f
        : relAngleDeg switch {
            0   => thisBounds.Z2,
            90  => thisBounds.X2,
            180 => thisBounds.Z1,
            270 => thisBounds.X1,
            _   => 0f,
        };
    // Constant 0x3F7FC000 (1023/1024 = 0.99902344f) at DOL file 0x0497A4..0x0497B4.
    var insetHalfBound = MathF.Abs(thisHalfBound * 0.99902344f);

    var localPos = Vector3.Zero;
    if (nextBounds != null) {
      switch (snappedDirDeg) {
        case 0:
          localPos.Z = nextBounds.Z1 - insetHalfBound;
          break;
        case 180:
          localPos.Z = nextBounds.Z2 + insetHalfBound;
          break;
        case 90:
          localPos.X = nextBounds.X1 - insetHalfBound;
          break;
        case 270:
          localPos.X = nextBounds.X2 + insetHalfBound;
          break;
      }
    }

    localPos += linkOffset;

    var newPos = nextPos +
                 nextRight * localPos.X +
                 nextUp * localPos.Y +
                 nextFwd * localPos.Z;

    return new Matrix4x4(
        newRight.X, newRight.Y, newRight.Z, 0f,
        nextUp.X,   nextUp.Y,   nextUp.Z,   0f,
        newFwd.X,   newFwd.Y,   newFwd.Z,   0f,
        newPos.X,   newPos.Y,   newPos.Z,   1f);
  }
}

public static class XmlExtensions {
  public static IEnumerable<XmlNode> Children(
      this XmlNode xmlNode) => xmlNode.Cast<XmlNode>();

  public static IEnumerable<XmlNode> Children(
      this XmlNodeList xmlNodeList) => xmlNodeList.Cast<XmlNode>();

  public static string GetAttributeValue(this XmlNode xmlNode, string name)
    => xmlNode.Children()
              .Single(child => child.Attributes?["name"].Value == name)
              .FirstChild?.InnerText!;

  public static IColor GetAttributeColor(this XmlNode xmlNode, string name) {
    var bytes = GetAttributeValue(xmlNode, name)
                .Split(',')
                .Select(byte.Parse)
                .ToArray();

    return FinColor.FromRgbaBytes(bytes[0], bytes[1], bytes[2], bytes[3]);
  }

  public static IColor GetAttributeLightColor(this XmlNode xmlNode,
                                              string name) {
    // BW masks directional & ambient colors to RGB (0..23) and ignores alpha:
    // file 0x017BB4 (RAM 0x8001ABB4), file 0x017C4C (RAM 0x8001AC4C),
    // and GXSetChanAmbColor file 0x1616DC (RAM 0x801646DC).
    var rgbaColor = GetAttributeColor(xmlNode, name);
    return FinColor.FromRgbBytes(rgbaColor.Rb, rgbaColor.Gb, rgbaColor.Bb);
  }
}