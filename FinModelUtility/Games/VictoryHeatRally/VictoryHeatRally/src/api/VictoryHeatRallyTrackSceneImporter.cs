using System.Collections.Concurrent;
using System.Drawing;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;

using Assimp;

using fin.data.lazy;
using fin.image;
using fin.io;
using fin.math;
using fin.math.geometry;
using fin.model;
using fin.model.impl;
using fin.model.io.importers.assimp;
using fin.model.util;
using fin.scene;
using fin.util.asserts;
using fin.util.enumerables;
using fin.util.linq;
using fin.util.sets;

using gm.api;

using Newtonsoft.Json;

using vhr.json;

namespace vhr.api;

public sealed class VictoryHeatRallyTrackSceneFileBundle : ISceneFileBundle {
  public IReadOnlyTreeFile TrackJsonFile { get; set; }
  public IReadOnlyTreeDirectory ExtractedDirectory { get; set; }
  public IReadOnlyTreeDirectory DataDirectory { get; set; }
  public IReadOnlyTreeFile? MainFile => TrackJsonFile;
}

public sealed partial class VictoryHeatRallyTrackSceneImporter
    : ISceneImporter<VictoryHeatRallyTrackSceneFileBundle> {
  public IScene Import(VictoryHeatRallyTrackSceneFileBundle fileBundle) {
    var trackJsonFile = fileBundle.TrackJsonFile;

    var fileSet = fileBundle.MainFile.AsFileSet();
    var finScene = new SceneImpl { FileBundle = fileBundle, Files = fileSet };

    var finArea = finScene.AddArea();

    var rawJsonLines = trackJsonFile.ReadAllLines();
    var validJson = $"[{string.Join(',', rawJsonLines)}]";

    var trackItems = JsonConvert.DeserializeObject<List<TrackItem>>(validJson,
      new JsonSerializerSettings {
          Converters = [new SingleOrArrayConverter<string>()]
      })!;

    var visibleItems =
        trackItems.Where(i => i.type is "Model" or "Object" or "Sprite")
                  .ToArray();

    var spriteNames
        = trackItems
          .SelectMany(i => GetSpriteNamesForModel_(i.my_struct)
                           .ConcatIfNonnull(i.my_struct?.sprite_index)
                           .ConcatIfNonnull(i.floortex?.Yield()))
          .Where(s => s != null && s != "")
          .Distinct()
          .ToArray();

    var dataDirectory = fileBundle.DataDirectory;
    var spriteDirectory =
        fileBundle.ExtractedDirectory.AssertGetExistingSubdir("dataWin\\sprt");

    var imageBySpriteName = new ConcurrentDictionary<string, IReadOnlyImage>();
    Parallel.ForEach(
        spriteNames,
        spriteName => {
          if (spriteName == "<undefined>") {
            imageBySpriteName[spriteName] = FinImage.Create1x1FromColor(Color.Magenta);
            return;
          }

          if (!spriteDirectory.TryToGetExistingFile(
                  $"{spriteName}.png",
                  out var spriteFile)) {
            spriteFile =
                spriteDirectory.AssertGetExistingFile($"{spriteName}_0.png");
          }

          imageBySpriteName[spriteName] = FinImage.FromFile(spriteFile);
        });

    var lazySpriteModels
        = new LazyDictionary<(string spriteIndex, Vector2 scale, bool flipX), IReadOnlyModel>(tuple => {
          var (spriteName, scale, flipX) = tuple;

          var spriteModel = new ModelImpl
              { FileBundle = fileBundle, Files = fileSet };

          var spriteImage = imageBySpriteName[spriteName];

          var (spriteMaterial, spriteTexture) = spriteModel.MaterialManager
              .AddSimpleTextureMaterialFromImage(spriteImage);
          spriteMaterial.CullingMode = CullingMode.SHOW_FRONT_ONLY;
          spriteTexture.MinFilter = TextureMinFilter.NEAR;
          spriteTexture.MagFilter = TextureMagFilter.NEAR;

          var spriteSkin = spriteModel.Skin;
          var spriteMesh = spriteSkin.AddMesh();
          spriteMesh.AddSimpleYawOnlyBillboard(
              spriteModel.Skeleton.Root,
              spriteSkin,
              spriteImage.Width * scale.X,
              spriteImage.Height * scale.Y,
              spriteMaterial,
              true,
              flipX);

          return spriteModel;
        });

    var modelDirectory = dataDirectory.AssertGetExistingSubdir("MODEL");
    var trackItemIndexAndPaths
        = visibleItems.Select(i => i.my_struct?.model_index)
                      .Nonnull()
                      .Distinct()
                      .Select(i => (i.Value, GetPathForModelIndex_(i.Value)))
                      .ToArray();

    var trackItemCtxAndScenesByIndex = new (AssimpContext, Scene)?[
        trackItemIndexAndPaths.MaxOrDefault(t => t.Value, -1) + 1];

    var importer = new AssimpModelImporter();
    Parallel.ForEach(
        trackItemIndexAndPaths,
        tuple => {
          var (modelIndex, modelPath) = tuple;
          if (modelPath == null) {
            return;
          }
          
          trackItemCtxAndScenesByIndex[modelIndex]
              = importer.ImportScene(new AssimpModelFileBundle {
                  MainFile = modelDirectory.AssertGetExistingFile(modelPath)
              });
        });

    var lazyTrackItemModels
        = new LazyDictionary<(int, string?), IModel?>(tuple => {
          var (modelIndex, spriteName) = tuple;

          var ctxSceneTuple = trackItemCtxAndScenesByIndex[modelIndex];
          if (ctxSceneTuple == null) {
            return null;
          }

          var (ctx, assScene) = ctxSceneTuple.Value;
          var finModel = importer.Import(fileBundle, ctx, assScene);

          if (spriteName != null &&
              imageBySpriteName.TryGetValue(spriteName, out var spriteImage)) {
            var (finMaterial, finTexture)
                = finModel.MaterialManager.AddSimpleTextureMaterialFromImage(
                    spriteImage,
                    spriteName);
            finMaterial.CullingMode = CullingMode.SHOW_BOTH;
            finTexture.WrapModeU = finTexture.WrapModeV = WrapMode.REPEAT;
            finTexture.MinFilter = TextureMinFilter.NEAR;

            foreach (var primitive in
                     finModel.Skin.Meshes.SelectMany(m => m.Primitives)) {
              primitive.SetMaterial(finMaterial);
            }
          }

          return finModel;
        });

    trackItems.Where(i => i.type == "Other").TryGetSingle(out var otherTrackItem);

    var trackNodes = trackItems
                     .Where(i => i is { type: "Node", my_array: not null })
                     .Select(i => new TrackNode(i.my_array!))
                     .ToArray();

    if (dataDirectory.TryToGetExistingFile(
            Path.Join("TRK\\MODEL",
                      $"{trackJsonFile.NameWithoutExtension}.vbuff"),
            out var vbFile)) {
      fileSet.Add(vbFile);

      var trackModel =
          new VbModelImporter().Import(new VbModelFileBundle(vbFile));

      var (textureMaterial, texture) =
          trackModel.MaterialManager.AddSimpleTextureMaterialFromFile(
              spriteDirectory.AssertGetExistingFile("spr_roadtex_0.png"));
      textureMaterial.CullingMode = CullingMode.SHOW_BOTH;
      texture.MinFilter = TextureMinFilter.NEAR;
      texture.MagFilter = TextureMagFilter.NEAR;

      trackModel.Skin.Meshes[0].Primitives[0].SetMaterial(textureMaterial);

      var trackObject = finArea.AddRootNode();
      trackObject.AddSceneModel(trackModel);
    }

    var railsFile =
        GetRailTextureFile_(spriteDirectory, otherTrackItem?.timeofday ?? 0);
    if (dataDirectory.TryToGetExistingFile(
            Path.Join("TRK\\MODEL",
                      $"{trackJsonFile.NameWithoutExtension}B.vbuff"),
            out var wallVbFile)) {
      fileSet.Add(wallVbFile);

      var wallModel =
          new VbModelImporter().Import(new VbModelFileBundle(wallVbFile));
      var railsImage = FinImage.FromFile(railsFile);
      var wallMaterial = AddRailMaterial_(wallModel.MaterialManager,
                                          railsImage,
                                          railsFile.NameWithoutExtension.ToString());
      wallModel.Skin.Meshes[0].Primitives[0].SetMaterial(wallMaterial);

      var wallObject = finArea.AddRootNode();
      wallObject.Name = "Barriers";
      wallObject.AddSceneModel(wallModel);
    } else if (BuildProceduralWallModel_(fileBundle,
                                         fileSet,
                                         railsFile,
                                         trackNodes,
                                         otherTrackItem?.rally ?? 0) is { } wallModel) {
      var wallObject = finArea.AddRootNode();
      wallObject.Name = "Barriers";
      wallObject.AddSceneModel(wallModel);
    }

    // Gets nodes for track
    var nodePositions = trackNodes.Select(n => n.Translation).ToArray();
    {
      var nodesModel = new ModelImpl
          { FileBundle = fileBundle, Files = fileSet };
      var nodesMaterial = nodesModel.MaterialManager.AddNullMaterial();
      nodesMaterial.DepthMode = DepthMode.NONE;
      nodesMaterial.DepthCompareType = DepthCompareType.Always;

      var nodesSkin = nodesModel.Skin;
      var nodeVertices =
          nodePositions.Select(n => nodesSkin.AddVertex(n)).ToArray();

      var nodesMesh = nodesSkin.AddMesh();
      nodesMesh.AddLineStrip(nodeVertices);

      var nodesObject = finArea.AddRootNode();
      nodesObject.AddSceneModel(nodesModel);
    }

    var trackPath = new TrackPath(trackNodes);
    foreach (var trackItem in visibleItems) {
      var myStruct = trackItem.my_struct;

      var trackItemObj = finArea.AddRootNode();
      trackItemObj.SetRotationDegrees(0, myStruct?.rotation ?? 0, 0);

      switch (trackItem.type) {
        case "Model": {
          var position = myStruct != null && trackNodes.Length > 0
              ? trackPath.GetTranslationAtOffsetPercent(
                  myStruct.position ?? 0,
                  myStruct.xoff_percent ?? 0)
              : Vector3.Zero;
          position.Y *= myStruct?.follow ?? 0;
          trackItemObj.SetPosition(position);

          var modelIndex = myStruct?.model_index ?? -1;

          var sb = new StringBuilder();
          sb.Append($"Model# {modelIndex}");

          var path = GetPathForModelIndex_(modelIndex);
          if (path != null) {
            sb.Append($" ({path})");
          }

          var sprite = GetSelectedSpriteNameForModel_(myStruct);
          sb.Append($", tex: {sprite}");

          trackItemObj.Name = sb.ToString();

          var finModels
              = GenerateModelForTrackItemModel_(myStruct,
                                                lazyTrackItemModels);

          trackItemObj.SetScale(myStruct?.scale ?? 1);
          foreach (var finModel in finModels) {
            trackItemObj.AddSceneModel(finModel);
          }

          break;
        }
        case "Object": {
          var position = myStruct != null && trackNodes.Length > 0
              ? GetTrackPositionOrPercent_(
                  trackPath,
                  myStruct.position ?? 0,
                  myStruct.xoffset ?? 0,
                  myStruct.xoff_percent ?? 0)
              : Vector3.Zero;
          trackItemObj.SetPosition(position);
          trackItemObj.Name = $"Object";
          break;
        }
        case "Sprite": {
          var spriteIndex = myStruct!.sprite_index.AssertNonnull();
          var position = trackNodes.Length > 0
              ? GetTrackPositionOrPercent_(
                  trackPath,
                  myStruct.position ?? 0,
                  myStruct.xoffset ?? 0,
                  myStruct.xoff_percent ?? 0)
              : Vector3.Zero;

          float xScale;
          float yScale;
          if (IsPillarSprite_(spriteIndex)) {
            xScale = 1f;
            yScale = MathF.Abs(position.Y) / 192f + 2f / 3f;
            position.Y = 0f;
          } else {
            if ((myStruct.follow ?? 0) == 0) {
              position.Y = 0f;
            }
            var scale = myStruct.scale ?? 1f;
            xScale = scale;
            yScale = scale;
          }

          trackItemObj.SetPosition(position);

          var flipX = (myStruct.flip_x ?? 1) <= 0;
          var spriteModel = lazySpriteModels[(spriteIndex, new Vector2(xScale, yScale), flipX)];

          trackItemObj.Name = $"Sprite {spriteIndex}";
          trackItemObj.AddSceneModel(spriteModel);

          break;
        }
      }
    }

    // Adds floor
    if (otherTrackItem != null) {
      // TODO: Match bounds of scene

      var floorModel = new ModelImpl
          { FileBundle = fileBundle, Files = fileSet };

      var floorImage = imageBySpriteName[otherTrackItem.floortex.AssertNonnull()];

      var (floorMaterial, floorTexture) = floorModel.MaterialManager
                                                    .AddSimpleTextureMaterialFromImage(
                                                        floorImage);
      floorMaterial.CullingMode = CullingMode.SHOW_FRONT_ONLY;
      floorTexture.WrapModeU = floorTexture.WrapModeV = WrapMode.REPEAT;

      var textureSize = 250f;
      var textureRepeat = 250;
      var floorSize = textureSize * textureRepeat;

      var floorSkin = floorModel.Skin;
      var floorMesh = floorSkin.AddMesh();

      // TODO: Either off by one tile or flipped
      var ul = (new Vector3(-floorSize / 2, 0, -floorSize / 2), new Vector2(0, 0));
      var ur = (new Vector3(floorSize / 2, 0, -floorSize / 2), new Vector2(textureRepeat, 0));
      var ll = (new Vector3(-floorSize / 2, 0, floorSize / 2), new Vector2(0, textureRepeat));
      var lr = (new Vector3(floorSize / 2, 0, floorSize / 2), new Vector2(textureRepeat, textureRepeat));

      floorMesh.AddSimpleQuad(floorSkin, ul, ur, lr, ll, floorMaterial);

      finArea.AddRootNode().AddSceneModel(floorModel);
    }

    return finScene;
  }
  
  private static IReadOnlyTreeFile GetRailTextureFile_(
      IReadOnlyTreeDirectory spriteDirectory,
      int timeOfDay)
    => spriteDirectory.TryToGetExistingFile($"spr_rails_{timeOfDay}.png",
                                            out var railsFile)
        ? railsFile
        : spriteDirectory.AssertGetExistingFile("spr_rails_0.png");

  private static IMaterial AddRailMaterial_(
      IMaterialManager materialManager,
      IReadOnlyImage railsImage,
      string name) {
    var (wallMaterial, wallTexture) =
        materialManager.AddSimpleTextureMaterialFromImage(railsImage, name);
    wallMaterial.CullingMode = CullingMode.SHOW_BOTH;
    wallTexture.WrapModeU = wallTexture.WrapModeV = WrapMode.CLAMP;
    wallTexture.MinFilter = TextureMinFilter.NEAR;
    wallTexture.MagFilter = TextureMagFilter.NEAR;
    return wallMaterial;
  }

  private static ModelImpl? BuildProceduralWallModel_(
      ISceneFileBundle fileBundle,
      IReadOnlySet<IReadOnlyStandaloneFile> fileSet,
      IReadOnlyTreeFile railsFile,
      TrackNode[] trackNodes,
      int rally) {
    const float SEG_HEIGHT_OFFSET = 48f;
    const float BARRIER_HEIGHT = 192f;
    const float RAIL_TILE_WIDTH = 48f;

    var segmentCount = trackNodes.Length - rally;
    if (trackNodes.Length < 2 || segmentCount <= 0) {
      return null;
    }

    var hasAnyWall = false;
    for (var i = 0; i < segmentCount; ++i) {
      var node = trackNodes[i];
      if (node.MaybeLeftWallType > 0 || node.MaybeRightWallType > 0) {
        hasAnyWall = true;
        break;
      }
    }

    if (!hasAnyWall) {
      return null;
    }

    var railsImage = FinImage.FromFile(railsFile);
    var wallModel = new ModelImpl { FileBundle = fileBundle, Files = fileSet };
    var wallMaterial = AddRailMaterial_(wallModel.MaterialManager,
                                        railsImage,
                                        railsFile.NameWithoutExtension.ToString());

    var bwid = RAIL_TILE_WIDTH / railsImage.Width;
    var wallSkin = wallModel.Skin;
    var wallMesh = wallSkin.AddMesh();
    var quadVertices = new List<IReadOnlyVertex>();

    for (var i = 0; i < segmentCount; ++i) {
      var node = trackNodes[i];
      var nextNode = trackNodes[(i + 1) % trackNodes.Length];

      AddWallSegment_(wallSkin,
                      quadVertices,
                      node,
                      nextNode,
                      i,
                      node.MaybeLeftWallType,
                      1f,
                      bwid,
                      SEG_HEIGHT_OFFSET,
                      BARRIER_HEIGHT);
      AddWallSegment_(wallSkin,
                      quadVertices,
                      node,
                      nextNode,
                      i,
                      node.MaybeRightWallType,
                      -1f,
                      bwid,
                      SEG_HEIGHT_OFFSET,
                      BARRIER_HEIGHT);
    }

    if (quadVertices.Count == 0) {
      return null;
    }

    wallMesh.AddQuads(quadVertices).SetMaterial(wallMaterial);
    return wallModel;
  }

  private static void AddWallSegment_<TVertex>(
      ISkin<TVertex> skin,
      List<IReadOnlyVertex> quadVertices,
      TrackNode node,
      TrackNode nextNode,
      int segmentIndex,
      int wallType,
      float sideSign,
      float bwid,
      float segHeightOffset,
      float barrierHeight)
      where TVertex : INormalVertex, ISingleUvVertex {
    if (wallType <= 0) {
      return;
    }

    var u0 = (wallType - 1) * bwid * 2f + (segmentIndex % 2) * bwid;
    var u1 = u0 + bwid;

    var (p0Top, p0Bot) = ComputeWallEdge_(node,
                                          sideSign,
                                          segHeightOffset,
                                          barrierHeight);
    var (p1Top, p1Bot) = ComputeWallEdge_(nextNode,
                                          sideSign,
                                          segHeightOffset,
                                          barrierHeight);

    var normal = TriangleUtil.CalculateNormal(p0Top, p1Top, p0Bot);

    var v0 = skin.AddVertex(p0Top);
    v0.SetUv(u0, 0f);
    v0.SetLocalNormal(normal);

    var v1 = skin.AddVertex(p1Top);
    v1.SetUv(u1, 0f);
    v1.SetLocalNormal(normal);

    var v2 = skin.AddVertex(p1Bot);
    v2.SetUv(u1, 1f);
    v2.SetLocalNormal(normal);

    var v3 = skin.AddVertex(p0Bot);
    v3.SetUv(u0, 1f);
    v3.SetLocalNormal(normal);

    quadVertices.Add(v0);
    quadVertices.Add(v1);
    quadVertices.Add(v2);
    quadVertices.Add(v3);
  }

  private static (Vector3 top, Vector3 bottom) ComputeWallEdge_(
      TrackNode node,
      float sideSign,
      float segHeightOffset,
      float barrierHeight) {
    var halfWidth = node.Width * 0.5f;
    var tiltRad = node.TiltDegrees * MathF.PI / 180f;
    var sideSpan = halfWidth * MathF.Cos(tiltRad) * sideSign;
    var tiltZ = halfWidth * -MathF.Sin(tiltRad) * sideSign;

    var sideAngleRad = (node.ForwardAngleDegrees + 90f) * MathF.PI / 180f;
    var gmX = node.Translation.X + sideSpan * MathF.Cos(sideAngleRad);
    var gmY = node.Translation.Z - sideSpan * MathF.Sin(sideAngleRad);
    var botGmZ = (-node.Translation.Y - segHeightOffset) + tiltZ;

    var bottom = new Vector3(gmX, -botGmZ, gmY);
    var top = bottom with { Y = bottom.Y + barrierHeight };
    return (top, bottom);
  }

  private static Vector3 GetTrackPositionOrPercent_(
      TrackPath trackPath,
      int position,
      float xoffset,
      float xoffPercent)
    => xoffset != 0
        ? trackPath.GetTranslationAtOffset(position, xoffset)
        : trackPath.GetTranslationAtOffsetPercent(position, xoffPercent);

  private static bool IsPillarSprite_(string spriteName)
    => spriteName is "spr_desertpillar"
                  or "spr_desert_steelbeam"
                  or "spr_beach_concretebeam"
                  or "spr_beach_woodbeam"
                  or "spr_forestbeam"
                  or "spr_forest_woodbeam"
                  or "spr_bg_wakuland_woodpillar"
                  or "spr_bg_bikinicove_stonepillar";

  private static string? GetPathForModelIndex_(int modelIndex)
    => GetModelInfoForIndex_(modelIndex)?.Path;

  private static (string Path, string[] DefaultSprites)? GetModelInfoForIndex_(
      int modelIndex)
    => modelIndex switch {
        0 => ("Downtown/Building_A_1x1.obj", ["tex_buildings_1"]),
        1 => ("Downtown/Building_A_1x2.obj", ["tex_buildings_1"]),
        2 => ("Downtown/Building_A_2x1.obj", ["tex_buildings_1"]),
        3 => ("Downtown/Building_A_4x1.obj", ["tex_buildings_1"]),
        4 => ("Downtown/Building_A_L.obj", ["tex_buildings_1"]),
        5 => ("Downtown/Building_B_1x1.obj", ["tex_buildings_1"]),
        6 => ("Downtown/Building_B_1x2.obj", ["tex_buildings_1"]),
        7 => ("Downtown/Building_B_2x1.obj", ["tex_buildings_1"]),
        8 => ("Downtown/Building_C_1x1.obj", ["tex_buildings_1"]),
        9 => ("Downtown/Building_C_2x1.obj", ["tex_buildings_1"]),
        10 => ("Downtown/Building_D_1x1.obj", ["tex_buildings_1"]),
        11 => ("Downtown/Building_D_2x2.obj", ["tex_buildings_1"]),

        12 => ("Floor/Floor_airbase_asphault.obj", ["tex_steel_1"]),

        13 => ("Steel Buildings/Fort_Loggins_Hangar.obj", ["tex_Hangar_Texture_17"]),
        14 => ("Steel Buildings/Steel_Shed.obj", ["tex_steel_buildings"]),

        15 => ("Vehicles/Red_Bus.obj", ["tex_Truck_Bus_Texture_19"]),

        16 => ("Bikini Cove/Obj_cove_ziggurat_day.obj", ["tex_cove_stone"]),
        17 => ("Bikini Cove/Obj_cove_stone_platform_day.obj", ["tex_cove_stone"]),
        18 => ("Bikini Cove/Obj_cove_stone_pillar_day.obj", ["tex_cove_stone"]),
        19 => ("Bikini Cove/Obj_cove_block_day.obj", ["tex_cove_stone"]),

        20 => ("Downtown/City Overpass Short.obj", ["tex_cityoverpass_2"]),

        21 => ("Jungle/Jungle_Rock Wall.obj", ["tex_Jungle_Rock_Texture_7"]),
        22 => ("Jungle/Jungle_Stone Platform Arch.obj", ["tex_Jungle_Stone_Texture_4", "tex_ruins_block"]),
        23 => ("Jungle/Jungle_Stone Platforms Leaning.obj", ["tex_Jungle_Stone_Texture_4", "tex_ruins_block"]),
        24 => ("Jungle/Jungle_Stone_Pillar Grounded.obj", ["tex_Jungle_Stone_Texture_4", "tex_ruins_block"]),
        25 => ("Jungle/Jungle_Stone_Pillar Grounded.obj", ["tex_Jungle_Stone_Texture_4", "tex_ruins_block"]),
        26 => ("Jungle/Jungle_Stone_Platform Short.obj", ["tex_Jungle_Stone_Texture_4", "tex_ruins_block"]),
        27 => ("Jungle/Jungle_Stone_Platform.obj", ["tex_Jungle_Stone_Texture_4", "tex_ruins_block"]),
        28 => ("Jungle/Jungle_Tree Wall.obj", ["tex_Jungle_Tree_Texture_6"]),

        29 => ("Frostbite/Glacier_Long_Short.obj", ["tex_Glacier_Texture_9"]),
        30 => ("Frostbite/Glacier_Long_Tall.obj", ["tex_Glacier_Texture_9"]),
        31 => ("Frostbite/Glacier_Square_Short.obj", ["tex_Glacier_Texture_9"]),
        32 => ("Frostbite/Glacier_Square_Tall.obj", ["tex_Glacier_Texture_9"]),
        33 => ("Frostbite/Glacier_Tower_Short.obj", ["tex_Glacier_Texture_9"]),
        34 => ("Frostbite/Glacier_Tower_Tall.obj", ["tex_Glacier_Texture_9"]),
        35 => ("Frostbite/Snow_Green_House.obj", ["tex_Snow_House_Texture_10", "tex_db_house"]),
        36 => ("Frostbite/Snow_Red_House.obj", ["tex_Snow_House_Texture_10", "tex_db_house"]),
        37 => ("Frostbite/Snow_Yellow_House.obj", ["tex_Snow_House_Texture_10", "tex_db_house"]),
        38 => ("Frostbite/Snow_Pier_Long.obj", ["tex_Snow_Pier_Texture_8", "tex_unfrozen_pier"]),
        39 => ("Frostbite/Snow_Pier_Square.obj", ["tex_Snow_Pier_Texture_8", "tex_unfrozen_pier"]),

        40 => ("Forest/Tree Wall.obj", ["tex_treewall"]),
        41 => ("Forest/Tree Wall_sunset.obj", ["tex_treewall"]),
        42 => ("Forest/Tree Wall_night.obj", ["tex_treewall"]),
        43 => ("Forest/Tree Wall_night.obj", ["tex_treewall"]),

        44 => ("VHN/VHN_Billboard_Tower.obj", ["tex_VHN_Billboard_Tower_Texture_11"]),
        45 => ("VHN/VHN_Main_Stage.obj", ["tex_VHN_Main_Stage_Texture_12"]),
        46 => ("VHN/VHN_Stadium_Quad.obj", ["tex_VHN_Stadium_Seats_Texture_13"]),
        47 => ("VHN/VHN_Stadium_Seats_Double.obj", ["tex_VHN_Stadium_Seats_Texture_13"]),

        48 => ("Jungle/Jungle_Stone Wall.obj", ["tex_Jungle_Stone_Texture_4"]),

        49 => ("Forest/Forest_Tree Wall.obj", ["tex_treewall"]),

        50 => ("County/Danger_County_Barn_Closed.obj", ["tex_barn_texture"]),
        51 => ("County/Danger_County_Barn_Open.obj", ["tex_barn_texture"]),
        52 => ("County/Danger_County_Brush_Wall.obj", ["tex_Danger_County_Brush_Texture_15"]),
        53 => ("County/Wooden_Fence.obj", ["tex_fence_texture"]),

        54 => ("Bikini Cove/Sandbar_Large.obj", ["tex_Sandbar_Texture_22"]),
        55 => ("Bikini Cove/Sandbar_Long.obj", ["tex_Sandbar_Texture_22"]),
        56 => ("Bikini Cove/Sandbar_Longer.obj", ["tex_Sandbar_Texture_22"]),
        57 => ("Bikini Cove/Sandbar_Small.obj", ["tex_Sandbar_Texture_22"]),

        58 => ("Vehicles/Blue_Bus.obj", ["tex_Truck_Bus_Texture_19"]),
        59 => ("Vehicles/Blue_VHN Truck.obj", ["tex_Truck_Bus_Texture_19"]),
        60 => ("Vehicles/Boat_Big.obj", ["tex_Boats_Texture_20"]),
        61 => ("Vehicles/Boat_Small.obj", ["tex_Boats_Texture_20"]),
        62 => ("Vehicles/Hovercraft.obj", ["tex_Hovercraft_Texture_24"]),
        63 => ("Vehicles/Red_Team Truck.obj", ["tex_Truck_Bus_Texture_19"]),
        64 => ("Vehicles/Yellow_Bus.obj", ["tex_Truck_Bus_Texture_19"]),
        65 => ("Vehicles/Yellow_Team Truck.obj", ["tex_Truck_Bus_Texture_19"]),

        66 => ("Waku Land/Carousel.obj", ["tex_WakuTent_Carousel_Texture_26"]),
        67 => ("Waku Land/Kiosk.obj", ["tex_Kiosk_Texture_21"]),
        68 => ("Waku Land/Waku_Tent.obj", ["tex_WakuTent_Carousel_Texture_26"]),
        69 => ("Waku Land/Wooden_Coaster.obj", ["tex_WoodCoaster_Texture_25"]),
        70 => ("Waku Land/Drop_Tower.obj", ["tex_Drop_Tower_Texture_28", "tex_mineshaft_droptower"]),

        71 => ("Frostbite/Igloo.obj", ["tex_Igloo_Texture_23"]),

        72 => ("Beach/Tiki_Bar.obj", ["tex_Tiki_Bar_Texture_27"]),
        73 => ("Beach/Tiki_Hut.obj", ["tex_Tiki_Hut_Texture_29"]),

        74 => ("Forest/Castle_Bridge.obj", ["tex_Castle_Texture_31"]),
        75 => ("Forest/Castle_L Fortress.obj", ["tex_Castle_Texture_31"]),
        76 => ("Forest/Castle_Ruins.obj", ["tex_Castle_Texture_31"]),
        77 => ("Forest/Castle_Tower.obj", ["tex_Castle_Texture_31"]),
        78 => ("Forest/Castle_Wall Darker.obj", ["tex_Castle_Texture_31"]),
        79 => ("Forest/Castle_Wall Lighter.obj", ["tex_Castle_Texture_31"]),

        80 => ("Jungle/Jungle_Hut.obj", ["tex_Jungle_Hut_Texture_32"]),

        81 => ("Mineshaft/Log_Stack.obj", ["tex_Mineshaft_Texture_30"]),
        82 => ("Mineshaft/Ore.obj", ["tex_Mineshaft_Texture_30"]),
        83 => ("Mineshaft/Timbering.obj", ["tex_Mineshaft_Texture_30"]),

        84 => ("Jungle/Jungle_Stone Arch.obj", ["tex_Jungle_Stone_Texture_4"]),

        85 => ("VHN/Veloci-Dome.obj", ["tex_Veloci_Dome_Texture_34"]),

        86 => ("Forest/Half_Timbered House Short.obj", ["tex_Half_Timbered_House_Texture_33"]),
        87 => ("Forest/Half_Timbered House Tall.obj", ["tex_Half_Timbered_House_Texture_33"]),

        _ => null,
    };

  [GeneratedRegex("@ref sprite\\(([a-zA-Z0-9_]+)\\)")]
  private static partial Regex REF_SPRITE_REGEX();

  private static IEnumerable<string> GetSpriteNamesForModel_(
      TrackItemStruct? trackItem) {
    var vhrModel = trackItem?.model;
    if (vhrModel == null) {
      yield break;
    }

    var yieldedAny = false;
    if (vhrModel.sprite != null) {
      var refSpriteRegex = REF_SPRITE_REGEX();
      foreach (var sprite in vhrModel.sprite) {
        var match = refSpriteRegex.Match(sprite);
        if (match.Success) {
          yieldedAny = true;
          yield return match.Groups[1].Value;
        }
      }
    }

    if (!yieldedAny &&
        trackItem?.model_index is { } modelIndex &&
        GetModelInfoForIndex_(modelIndex)?.DefaultSprites is { } defaults) {
      foreach (var defaultSprite in defaults) {
        yield return defaultSprite;
      }
    }
  }

  private static string? GetSelectedSpriteNameForModel_(
      TrackItemStruct? trackItem) {
    var spriteNames = GetSpriteNamesForModel_(trackItem).ToArray();
    if (spriteNames.Length == 0) {
      return null;
    }

    var altIndex = Math.Clamp(trackItem?.alt_texture ?? 0,
                              0,
                              spriteNames.Length - 1);
    return spriteNames[altIndex];
  }

  private static IEnumerable<IModel> GenerateModelForTrackItemModel_(
      TrackItemStruct? trackItem,
      ILazyDictionary<(int, string?), IModel?> lazyTrackItemModels) {
    var vhrModel = trackItem?.model;
    if (vhrModel == null) {
      yield break;
    }

    var spriteName = GetSelectedSpriteNameForModel_(trackItem);

    if (trackItem.model_index is { } modelIndex &&
        lazyTrackItemModels[(modelIndex, spriteName)] is { } lazyModel) {
      yield return lazyModel;
      yield break;
    }

    if (vhrModel.cmesh?.triangles == null) {
      yield break;
    }

    var cmesh = vhrModel.cmesh;

    var finModel = ModelImpl.CreateForViewer();

    var vhrVertices = cmesh.triangles.SelectMany(t => t.SeparateTriplets());

    var finSkin = finModel.Skin;
    var finVertices = vhrVertices.Select(position => {
                                   var finVertex = finSkin.AddVertex(position.X,
                                     -position.Z,
                                     position.Y);

                                   return (IReadOnlyVertex) finVertex;
                                 })
                                 .ToArray();

    finSkin.AddMesh().AddTriangles(finVertices);

    yield return finModel;
  }
}