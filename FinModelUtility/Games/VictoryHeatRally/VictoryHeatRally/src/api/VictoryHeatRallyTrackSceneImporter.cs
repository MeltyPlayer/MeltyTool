using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;

using Assimp;

using fin.animation.keyframes;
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
          Converters = [
              new SingleOrArrayConverter<string>(),
              new BooleanNumberConverter(),
          ]
      })!;

    var visibleItems =
        trackItems.Where(i => i.type is "Model" or "Object" or "Sprite")
                  .ToArray();

    trackItems.Where(i => i.type == "Other").TryGetSingle(out var otherTrackItem);

    // Environment flags and defaults from gml_Object_obj_main_Create_0 (add_track),
    // gml_GlobalScript_import_track, and gml_Object_obj_floor_Draw_0.
    var timeOfDay = otherTrackItem?.timeofday ?? 0;
    var rally = otherTrackItem?.rally ?? 0;
    var trackName = trackJsonFile.NameWithoutExtension.ToString();
    var environment = GetEnvironmentForTrackName_(trackName);
    var isTouge = environment == 6;
    var isFort = environment == 11;
    var waterFront = environment switch {
        13 => 2,
        5 => 1,
        _ => otherTrackItem?.floortex switch {
            "spr_floor_river_bottom" => 2,
            "spr_bg_searuins_water" => 1,
            _ => 0,
        },
    };

    // Parsed per gml_GlobalScript_import_track ("Backgrounds" / "Other".fog_enabled)
    // for future skybox/parallax (gml_GlobalScript_draw_parallax) and fog support.
    trackItems.Where(i => i.type == "Backgrounds")
              .TryGetSingle(out var backgroundsTrackItem);
    var backgroundLayers = ParseBackgroundLayers_(backgroundsTrackItem);
    var fogEnabled = (otherTrackItem?.fog_enabled ?? 0) != 0;
    // Checkpoints spawn StartFinishBox arches in gml_Object_obj_track_Draw_0.
    var checkpointIndices = trackItems
                            .Where(i => i is { type: "Checkpoints", my_number: not null })
                            .Select(i => i.my_number!.Value)
                            .ToArray();
    var hasArches = otherTrackItem?.startpos != null || checkpointIndices.Length > 0;

    var animatedSpriteNames = trackItems
        .Where(i => i.type == "Object")
        .Select(i => GetObjectVisual_(i.my_struct?.@object, timeOfDay))
        .Where(v => v is { IsAnimated: true })
        .Select(v => v!.Value.SpriteName)
        .Distinct()
        .ToHashSet();

    var spriteNames
        = trackItems
          .SelectMany(i => GetSpriteNamesForModel_(i.my_struct)
                           .ConcatIfNonnull(i.my_struct?.sprite_index)
                           .ConcatIfNonnull(
                               i.type == "Object"
                                   ? GetObjectVisual_(i.my_struct?.@object, timeOfDay)?.SpriteName
                                   : null))
          .ConcatIfNonnull(hasArches ? "tex_startfinishbox_3" : null)
          .Where(s => s != null && s != "")
          .Distinct()
          .ToArray();

    var dataDirectory = fileBundle.DataDirectory;
    var spriteDirectory =
        fileBundle.ExtractedDirectory.AssertGetExistingSubdir("dataWin\\sprt");

    var imageBySpriteName = new ConcurrentDictionary<string, IReadOnlyImage>();
    var framesByAnimatedSpriteName =
        new ConcurrentDictionary<string, IReadOnlyImage[]>();
    Parallel.ForEach(
        spriteNames,
        spriteName => {
          if (spriteName == "<undefined>") {
            imageBySpriteName[spriteName] = FinImage.Create1x1FromColor(Color.Magenta);
            return;
          }

          if (animatedSpriteNames.Contains(spriteName)) {
            var frameFiles =
                TryGetSubimageSequenceFiles_(spriteDirectory, spriteName);
            if (frameFiles.Length == 0) {
              imageBySpriteName[spriteName] =
                  FinImage.Create1x1FromColor(Color.Magenta);
              return;
            }

            var frameImages = frameFiles.Select(FinImage.FromFile).ToArray();
            framesByAnimatedSpriteName[spriteName] = frameImages;
            imageBySpriteName[spriteName] = frameImages[0];
            return;
          }

          imageBySpriteName[spriteName] =
              LoadSubimageOrMagenta_(spriteDirectory, spriteName, timeOfDay).Image;
        });

    var lazySpriteModels
        = new LazyDictionary<(string spriteIndex, Vector2 scale, bool flipX, bool alignBottom, bool isAnimated), IReadOnlyModel>(tuple => {
          var (spriteName, scale, flipX, alignBottom, isAnimated) = tuple;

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
              alignBottom,
              flipX);

          if (isAnimated &&
              framesByAnimatedSpriteName.TryGetValue(spriteName, out var frames) &&
              frames.Length > 1) {
            AddSpriteFlipbookAnimation_(spriteModel, spriteTexture, frames);
          }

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

    var trackNodes = trackItems
                     .Where(i => i is { type: "Node", my_array: not null })
                     .Select(i => new TrackNode(i.my_array!))
                     .ToArray();

    var (roadImage, roadTextureName) =
        LoadSubimageOrMagenta_(spriteDirectory, "spr_roadtex", timeOfDay);
    if (dataDirectory.TryToGetExistingFile(
            Path.Join("TRK\\MODEL", $"{trackName}.vbuff"),
            out var vbFile)) {
      fileSet.Add(vbFile);

      var trackModel =
          new VbModelImporter().Import(new VbModelFileBundle(vbFile));
      var roadMaterial = AddRoadMaterial_(trackModel.MaterialManager,
                                          roadImage,
                                          roadTextureName);
      trackModel.Skin.Meshes[0].Primitives[0].SetMaterial(roadMaterial);

      var trackObject = finArea.AddRootNode();
      trackObject.Name = "Road";
      trackObject.AddSceneModel(trackModel);
    } else if (BuildProceduralRoadModel_(fileBundle,
                                         fileSet,
                                         roadImage,
                                         roadTextureName,
                                         trackNodes,
                                         rally,
                                         isTouge) is { } trackModel) {
      var trackObject = finArea.AddRootNode();
      trackObject.Name = "Road";
      trackObject.AddSceneModel(trackModel);
    }

    var (railsImage, railsTextureName) =
        LoadSubimageOrMagenta_(spriteDirectory, "spr_rails", timeOfDay);
    if (dataDirectory.TryToGetExistingFile(
            Path.Join("TRK\\MODEL", $"{trackName}B.vbuff"),
            out var wallVbFile)) {
      fileSet.Add(wallVbFile);

      var wallModel =
          new VbModelImporter().Import(new VbModelFileBundle(wallVbFile));
      var wallMaterial = AddRailMaterial_(wallModel.MaterialManager,
                                          railsImage,
                                          railsTextureName);
      wallModel.Skin.Meshes[0].Primitives[0].SetMaterial(wallMaterial);

      var wallObject = finArea.AddRootNode();
      wallObject.Name = "Barriers";
      wallObject.AddSceneModel(wallModel);
    } else if (BuildProceduralWallModel_(fileBundle,
                                         fileSet,
                                         railsImage,
                                         railsTextureName,
                                         trackNodes,
                                         rally) is { } wallModel) {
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
          var objectName = myStruct?.@object;
          trackItemObj.Name = objectName is { Length: > 0 }
              ? $"Object ({objectName})"
              : "Object";

          if (GetObjectVisual_(objectName, timeOfDay) is { } objVisual) {
            position.Y += objVisual.YOffset;
            trackItemObj.AddSceneModel(
                lazySpriteModels[(objVisual.SpriteName,
                                  Vector2.One,
                                  objVisual.FlipX,
                                  objVisual.AlignBottom,
                                  objVisual.IsAnimated)]);
          }

          trackItemObj.SetPosition(position);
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
          var spriteModel = lazySpriteModels[(spriteIndex, new Vector2(xScale, yScale), flipX, true, false)];

          trackItemObj.Name = $"Sprite {spriteIndex}";
          trackItemObj.AddSceneModel(spriteModel);

          break;
        }
      }
    }

    if (hasArches && trackNodes.Length > 0) {
      AddStartFinishAndCheckpointArches_(
          finArea,
          fileBundle,
          importer,
          modelDirectory,
          imageBySpriteName["tex_startfinishbox_3"],
          trackNodes,
          trackPath,
          otherTrackItem?.startpos,
          checkpointIndices);
    }

    // Adds floor and water planes matching obj_floor_Draw_0.
    if (otherTrackItem != null) {
      const float FLOOR_WIDTH = 40000f;
      if (!isTouge &&
          otherTrackItem.floortex is { Length: > 0 } floorTex &&
          floorTex != "<undefined>") {
        var floorY = -(1f + waterFront * 48f + (isFort ? 1f : 0f));
        var (floorImage, floorTextureName) =
            LoadSubimageOrMagenta_(spriteDirectory, floorTex, timeOfDay);
        AddTiledGroundPlane_(finArea,
                             fileBundle,
                             fileSet,
                             floorImage,
                             floorTextureName,
                             floorY,
                             FLOOR_WIDTH,
                             256f,
                             "Floor");
      }

      if (waterFront > 0) {
        var waterMidSprite = waterFront == 1
            ? "spr_texture_water_mid"
            : "spr_floor_river_mid";
        var waterTopSprite = waterFront == 1
            ? "spr_texture_water_top"
            : "spr_floor_river_top";
        var (waterMidImage, waterMidTextureName) =
            LoadSubimageOrMagenta_(spriteDirectory, waterMidSprite, timeOfDay);
        var (waterTopImage, waterTopTextureName) =
            LoadSubimageOrMagenta_(spriteDirectory, waterTopSprite, timeOfDay);
        AddTiledGroundPlane_(finArea,
                             fileBundle,
                             fileSet,
                             waterMidImage,
                             waterMidTextureName,
                             31f,
                             FLOOR_WIDTH,
                             256f,
                             "Water Mid");
        AddTiledGroundPlane_(finArea,
                             fileBundle,
                             fileSet,
                             waterTopImage,
                             waterTopTextureName,
                             34f,
                             FLOOR_WIDTH,
                             512f,
                             "Water Top",
                             animateWater: true);
      }
    }

    return finScene;
  }
  
  /// <summary>
  ///   Resolves a sprite subimage matching GameMaker's <c>sprite_get_texture(..., timeofday)</c>
  ///   in <c>gml_Object_obj_track_Draw_0</c> / <c>gml_Object_obj_floor_Draw_0</c> and
  ///   <c>spriteobj.image_index = obj_track.timeofday</c> in <c>gml_Object_obj_sprites_Other_10</c>.
  /// </summary>
  private static bool TryGetSubimageFile_(
      IReadOnlyTreeDirectory spriteDirectory,
      string spriteName,
      int subimageIndex,
      [NotNullWhen(true)] out IReadOnlyTreeFile? file) {
    if (spriteDirectory.TryToGetExistingFile(
            $"{spriteName}_{subimageIndex}.png",
            out var subimageFile)) {
      file = subimageFile;
      return true;
    }

    if (spriteDirectory.TryToGetExistingFile($"{spriteName}.png",
                                             out var singleFile)) {
      file = singleFile;
      return true;
    }

    if (spriteDirectory.TryToGetExistingFile($"{spriteName}_0.png",
                                             out var firstFile)) {
      file = firstFile;
      return true;
    }

    file = null;
    return false;
  }

  private static (IReadOnlyImage Image, string TextureName) LoadSubimageOrMagenta_(
      IReadOnlyTreeDirectory spriteDirectory,
      string spriteName,
      int subimageIndex)
    => TryGetSubimageFile_(spriteDirectory, spriteName, subimageIndex, out var file)
        ? (FinImage.FromFile(file), file.NameWithoutExtension.ToString())
        : (FinImage.Create1x1FromColor(Color.Magenta), spriteName);

  /// <summary>
  ///   Collects all contiguous animation subimages (<c>{spriteName}_0.png</c>,
  ///   <c>{spriteName}_1.png</c>, ...) for animated sprites in <c>dataWin\sprt</c>.
  /// </summary>
  private static IReadOnlyTreeFile[] TryGetSubimageSequenceFiles_(
      IReadOnlyTreeDirectory spriteDirectory,
      string spriteName) {
    var files = new List<IReadOnlyTreeFile>();
    for (var i = 0; ; ++i) {
      if (!spriteDirectory.TryToGetExistingFile(
              $"{spriteName}_{i}.png",
              out var subimageFile)) {
        break;
      }

      files.Add(subimageFile);
    }

    if (files.Count == 0 &&
        TryGetSubimageFile_(spriteDirectory, spriteName, 0, out var singleFile)) {
      files.Add(singleFile);
    }

    return files.ToArray();
  }

  /// <summary>
  ///   Builds a flat tiled ground quad at the game's floor/water elevation, matching
  ///   <c>vfloor</c> (256x256 tile scale) and <c>vfloor2</c> (512x512 tile scale) from
  ///   <c>gml_Object_obj_track_Create_0</c> and <c>gml_Object_obj_floor_Draw_0</c>.
  /// </summary>
  private static void AddTiledGroundPlane_(
      ISceneArea finArea,
      ISceneFileBundle fileBundle,
      IReadOnlySet<IReadOnlyStandaloneFile> fileSet,
      IReadOnlyImage textureImage,
      string textureName,
      float y,
      float size,
      float tileSize,
      string name,
      bool animateWater = false) {
    var model = new ModelImpl { FileBundle = fileBundle, Files = fileSet };
    var (material, texture) =
        model.MaterialManager.AddSimpleTextureMaterialFromImage(
            textureImage,
            textureName);
    material.CullingMode = CullingMode.SHOW_BOTH;
    texture.WrapModeU = texture.WrapModeV = WrapMode.REPEAT;
    texture.MinFilter = TextureMinFilter.NEAR;
    texture.MagFilter = TextureMagFilter.NEAR;

    if (animateWater) {
      AddWaterScrollAnimation_(model, texture);
    }

    var halfSize = size * 0.5f;
    var repeat = size / tileSize;
    var ul = (new Vector3(-halfSize, y, -halfSize), new Vector2(0, 0));
    var ur = (new Vector3(halfSize, y, -halfSize), new Vector2(repeat, 0));
    var ll = (new Vector3(-halfSize, y, halfSize), new Vector2(0, repeat));
    var lr = (new Vector3(halfSize, y, halfSize), new Vector2(repeat, repeat));

    var skin = model.Skin;
    skin.AddMesh().AddSimpleQuad(skin, ul, ur, lr, ll, material);

    var obj = finArea.AddRootNode();
    obj.Name = name;
    obj.AddSceneModel(model);
  }

  /// <summary>
  ///   Approximates GameMaker's <c>sh_water</c> fragment shader (driven by
  ///   <c>gml_Object_obj_floor_Draw_0</c> with <c>water_time = current_time</c>).
  ///   <para>
  ///     Slightly inaccurate compared to <c>sh_water</c> because Fin's
  ///     <c>TextureTracks</c> only supports a uniform affine UV transform across the
  ///     entire mesh rather than per-pixel shader evaluation: the spatial
  ///     <c>scroll.x * 20.0</c> and <c>scroll.x * 6.0</c> wave terms are omitted, and the
  ///     temporal <c>cos</c>/<c>sin</c> frequencies are adjusted slightly from <c>1.0</c> /
  ///     <c>2.0</c> rad/s to <c>6 * 2π / 40</c> and <c>12 * 2π / 40</c> rad/s so the 40s
  ///     animation loops cleanly with a +1 UV tile wrap.
  ///   </para>
  /// </summary>
  private static void AddWaterScrollAnimation_(
      ModelImpl model,
      ITexture waterTexture) {
    // sh_water computes:
    //   xangle = mod(time * 0.001, 2*PI); yangle = mod(time * 0.002, 2*PI);
    //   scroll = v_vTexcoord + vec2(time * 0.000025);
    //   distort = vec2(scroll.x + cos(scroll.x * 20.0 + xangle) * 0.035,
    //                  scroll.y + sin(scroll.x * 6.0  + yangle) * 0.02);
    // Without per-pixel distortion, Fin animates uniform diagonal scroll + temporal sway.
    const float DURATION_SECONDS = 40f;
    const float FRAME_RATE = 30f;
    const int FRAME_COUNT = 1200;
    const int FRAME_STEP = 5;

    const float SCROLL_SPEED = 0.025f;
    const float AMP_X = 0.035f;
    const float AMP_Y = 0.02f;
    const float OMEGA_X = 6f * MathF.PI * 2f / DURATION_SECONDS;
    const float OMEGA_Y = 12f * MathF.PI * 2f / DURATION_SECONDS;

    var animation = model.AnimationManager.AddAnimation();
    animation.Name = "water_scroll";
    animation.FrameRate = FRAME_RATE;
    animation.FrameCount = FRAME_COUNT;
    animation.UseLoopingInterpolation = false;

    var textureTracks = animation.AddTextureTracks(waterTexture);
    var sampleCount = FRAME_COUNT / FRAME_STEP + 1;
    var translations =
        textureTracks.UseSeparateTranslationKeyframesWithTangents(
            sampleCount,
            sampleCount,
            0,
            FRAME_COUNT);

    for (var frame = 0; frame <= FRAME_COUNT; frame += FRAME_STEP) {
      var t = frame / FRAME_RATE;
      var u = SCROLL_SPEED * t + AMP_X * MathF.Cos(OMEGA_X * t);
      var v = SCROLL_SPEED * t + AMP_Y * MathF.Sin(OMEGA_Y * t);
      var du = (SCROLL_SPEED - AMP_X * OMEGA_X * MathF.Sin(OMEGA_X * t)) /
               FRAME_RATE;
      var dv = (SCROLL_SPEED + AMP_Y * OMEGA_Y * MathF.Cos(OMEGA_Y * t)) /
               FRAME_RATE;

      translations.Axes[0].SetKeyframe(frame, u, du);
      translations.Axes[1].SetKeyframe(frame, v, dv);
    }
  }

  /// <summary>
  ///   Animates multi-frame billboard signs matching <c>obj_main.n / 2</c> frame
  ///   stepping in <c>gml_Object_obj_camera_Draw_0</c> (<c>sh_billboard_animated</c>)
  ///   and <c>gml_Object_obj_sign_arrowR_Draw_0</c> (60fps step / 2 = 30fps).
  /// </summary>
  private static void AddSpriteFlipbookAnimation_(
      ModelImpl model,
      ITexture baseTexture,
      IReadOnlyImage[] frames) {
    const float FRAME_RATE = 30f;

    var frameCount = frames.Length;
    var animation = model.AnimationManager.AddAnimation();
    animation.Name = "sign_flipbook";
    animation.FrameRate = FRAME_RATE;
    animation.FrameCount = frameCount;
    animation.UseLoopingInterpolation = false;

    var textureTracks = animation.AddTextureTracks(baseTexture);
    var flipbookSwaps =
        textureTracks.UseFlipbookSwapKeyframes(frameCount, frameCount);
    flipbookSwaps.SetKeyframe(0, baseTexture);

    for (var i = 1; i < frameCount; ++i) {
      var frameTexture = model.MaterialManager.CreateTexture(frames[i]);
      frameTexture.MinFilter = TextureMinFilter.NEAR;
      frameTexture.MagFilter = TextureMagFilter.NEAR;
      flipbookSwaps.SetKeyframe(i, frameTexture);
    }
  }

  /// <summary>
  ///   Maps a track filename to <c>track_data.environment</c> as registered by
  ///   <c>gml_Script_add_track</c> in <c>gml_Object_obj_main_Create_0</c> (used by
  ///   <c>gml_GlobalScript_import_track</c> to configure touge/fort/water overrides).
  /// </summary>
  private static int? GetEnvironmentForTrackName_(string trackName)
    => trackName switch {
        "Above the City" => 10,
        "Agedashi Uphill" => 6,
        "Airport Lap" => 11,
        "Alpine Ascent" => 8,
        "Ancient Arena" => 5,
        "Balloon Track" => 3,
        "Baytona Blast" => 0,
        "Baytona Tri-Speedway" => 0,
        "Canyon Ride" => 2,
        "Castleground Road" => 1,
        "City Sprint" => 10,
        "Concrete Jungle" => 10,
        "Country Road" => 9,
        "Cove Circuit" => 5,
        "Desert Dash" => 2,
        "Dirt Dash" => 9,
        "Dirt Drift Stadium" => 4,
        "Dustee Road" => 9,
        "Endless Season" => 8,
        "Forest Run" => 1,
        "Give it Together" => 8,
        "Gymkhana" => 4,
        "Hi-Bank Haven" => 4,
        "High-Speed Arena" => 4,
        "Hyper Bend!" => 3,
        "Lavendel Loop" => 1,
        "Marina Madness" => 10,
        "Mineshaft Rally" => 2,
        "Redout Runway" => 11,
        "Riverside" => 7,
        "Road to Ruin" => 5,
        "Rumble Rampage" => 7,
        "Sandblast Highway" => 2,
        "Seaside Street" => 0,
        "Side by Side" => 6,
        "SideWinder" => 3,
        "Slide Stadium" => 4,
        "Snake Way" => 5,
        "Snowbound Landscape" => 8,
        "Steel Run" => 3,
        "Taking Flight" => 11,
        "The Cone Zone" => 0,
        "The Dreadnaught" => 6,
        "Tournament Grounds" => 1,
        "Training Grounds" => 0,
        "Treetop Drive" => 7,
        "Tropical Rush" => 7,
        "Veloci-dome" => 4,
        "Waku Waku Coaster" => 3,
        "Winding Heat" => 6,
        _ => null,
    };

  /// <summary>
  ///   Creates the road surface material matching <c>gml_Object_obj_track_Draw_0</c>.
  /// </summary>
  private static IMaterial AddRoadMaterial_(
      IMaterialManager materialManager,
      IReadOnlyImage roadImage,
      string name) {
    var (roadMaterial, roadTexture) =
        materialManager.AddSimpleTextureMaterialFromImage(roadImage, name);
    roadMaterial.CullingMode = CullingMode.SHOW_BOTH;
    roadTexture.WrapModeU = roadTexture.WrapModeV = WrapMode.REPEAT;
    roadTexture.MinFilter = TextureMinFilter.NEAR;
    roadTexture.MagFilter = TextureMagFilter.NEAR;
    return roadMaterial;
  }

  /// <summary>
  ///   Generates a procedural road mesh along the track nodes matching the road pass in
  ///   <c>gml_GlobalScript_build_model</c> when no pre-baked <c>.vbuff</c> exists.
  /// </summary>
  private static ModelImpl? BuildProceduralRoadModel_(
      ISceneFileBundle fileBundle,
      IReadOnlySet<IReadOnlyStandaloneFile> fileSet,
      IReadOnlyImage roadImage,
      string roadTextureName,
      TrackNode[] trackNodes,
      int rally,
      bool isTouge) {
    const float SEG_HEIGHT_OFFSET = 48f;
    const float ROAD_TILE_SIZE = 96f;

    var segmentCount = trackNodes.Length - rally;
    if (trackNodes.Length < 2 || segmentCount <= 0) {
      return null;
    }

    var roadModel = new ModelImpl { FileBundle = fileBundle, Files = fileSet };
    var roadMaterial = AddRoadMaterial_(roadModel.MaterialManager,
                                        roadImage,
                                        roadTextureName);

    var wid = ROAD_TILE_SIZE / roadImage.Width;
    var hei = (ROAD_TILE_SIZE / roadImage.Height) * 0.5f;
    var roadSkin = roadModel.Skin;
    var quadVertices = new List<IReadOnlyVertex>();
    var gap = false;

    for (var i = 0; i < segmentCount; ++i) {
      var node = trackNodes[i];
      if (node.MaybeTrackType == 256) {
        gap = true;
        continue;
      }

      var nextNode = trackNodes[(i + 1) % trackNodes.Length];
      var yTex = (i % 2) * hei + node.MaybeTrackType * hei * 2f;

      var tiltRad0 = node.TiltDegrees * MathF.PI / 180f;
      var tiltX0 = MathF.Cos(tiltRad0);
      var tiltY0 = -MathF.Sin(tiltRad0);

      var tiltRad1 = nextNode.TiltDegrees * MathF.PI / 180f;
      var tiltX1 = MathF.Cos(tiltRad1);
      var tiltY1 = -MathF.Sin(tiltRad1);

      var nWid = node.Width * 0.5f * tiltX0;
      var off = 64f * tiltX0;
      var cen = 32f * tiltX0;
      var nnWid = nextNode.Width * 0.5f * tiltX1;
      var nOff = 64f * tiltX1;
      var nCen = 32f * tiltX1;

      var nTilt = node.Width * 0.5f * tiltY0;
      var oTilt = (node.Width * 0.5f - 64f) * tiltY0;
      var cTilt = 32f * tiltY0;
      var nnTilt = nextNode.Width * 0.5f * tiltY1;
      var noTilt = (nextNode.Width * 0.5f - 64f) * tiltY1;
      var ncTilt = 32f * tiltY1;

      var gz = -node.Translation.Y;
      var gnz = -nextNode.Translation.Y;
      var nz = gz - SEG_HEIGHT_OFFSET;
      var nnz = gnz - SEG_HEIGHT_OFFSET;

      var p0 = ComputeRoadPoint_(node, nWid, 90f, nz + nTilt);
      var p1 = ComputeRoadPoint_(node, nWid - off, 90f, nz + oTilt);
      var p2 = ComputeRoadPoint_(node, cen, 90f, nz + cTilt);
      var p3 = ComputeRoadPoint_(node, cen, -90f, nz - cTilt);
      var p4 = ComputeRoadPoint_(node, nWid - off, -90f, nz - oTilt);
      var p5 = ComputeRoadPoint_(node, nWid, -90f, nz - nTilt);
      var gL = ComputeRoadPoint_(node, nWid, 90f, gz + nTilt);
      var gR = ComputeRoadPoint_(node, nWid, -90f, gz - nTilt);

      var np0 = ComputeRoadPoint_(nextNode, nnWid, 90f, nnz + nnTilt);
      var np1 = ComputeRoadPoint_(nextNode, nnWid - nOff, 90f, nnz + noTilt);
      var np2 = ComputeRoadPoint_(nextNode, nCen, 90f, nnz + ncTilt);
      var np3 = ComputeRoadPoint_(nextNode, nCen, -90f, nnz - ncTilt);
      var np4 = ComputeRoadPoint_(nextNode, nnWid - nOff, -90f, nnz - noTilt);
      var np5 = ComputeRoadPoint_(nextNode, nnWid, -90f, nnz - nnTilt);
      var ngL = ComputeRoadPoint_(nextNode, nnWid, 90f, gnz + nnTilt);
      var ngR = ComputeRoadPoint_(nextNode, nnWid, -90f, gnz - nnTilt);

      AddRoadQuad_(roadSkin, quadVertices, p0, (wid * 0f, yTex), p1, (wid * 1f, yTex), np1, (wid * 1f, yTex + hei), np0, (wid * 0f, yTex + hei));
      AddRoadQuad_(roadSkin, quadVertices, p1, (wid * 1f, yTex), p2, (wid * 2f, yTex), np2, (wid * 2f, yTex + hei), np1, (wid * 1f, yTex + hei));
      AddRoadQuad_(roadSkin, quadVertices, p2, (wid * 2f, yTex), p3, (wid * 3f, yTex), np3, (wid * 3f, yTex + hei), np2, (wid * 2f, yTex + hei));
      AddRoadQuad_(roadSkin, quadVertices, p3, (wid * 3f, yTex), p4, (wid * 4f, yTex), np4, (wid * 4f, yTex + hei), np3, (wid * 3f, yTex + hei));
      AddRoadQuad_(roadSkin, quadVertices, p4, (wid * 4f, yTex), p5, (wid * 5f, yTex), np5, (wid * 5f, yTex + hei), np4, (wid * 4f, yTex + hei));
      AddRoadQuad_(roadSkin, quadVertices, gR, (wid * 6f, yTex), p5, (wid * 5f, yTex), np5, (wid * 5f, yTex + hei), ngR, (wid * 6f, yTex + hei));

      if (!isTouge) {
        AddRoadQuad_(roadSkin, quadVertices, gL, (wid * 11f, yTex), gR, (wid * 6f, yTex), ngR, (wid * 6f, yTex + hei), ngL, (wid * 11f, yTex + hei));
      }

      AddRoadQuad_(roadSkin, quadVertices, gL, (wid * 11f, yTex), p0, (wid * 12f, yTex), np0, (wid * 12f, yTex + hei), ngL, (wid * 11f, yTex + hei));

      if (nextNode.MaybeTrackType == 256) {
        AddRoadQuad_(roadSkin, quadVertices, ngL, (wid * 6f, yTex + hei), ngR, (wid * 11f, yTex + hei), np5, (wid * 11f, yTex), np0, (wid * 6f, yTex));
      }

      if (gap) {
        AddRoadQuad_(roadSkin, quadVertices, gL, (wid * 5f, yTex + hei), gR, (wid * 12f, yTex + hei), p5, (wid * 12f, yTex), p0, (wid * 5f, yTex));
        gap = false;
      }

      if (isTouge) {
        var xTex = ((i + 1) % 2) * 0.5f;
        var hHei = hei * 2f;
        var baseR = ComputeRoadPoint_(node, nWid, -90f, -nTilt);
        var nextBaseR = ComputeRoadPoint_(nextNode, nnWid, -90f, -nnTilt);
        AddRoadQuad_(roadSkin,
                     quadVertices,
                     baseR,
                     (wid * (xTex + 12f), (nz / SEG_HEIGHT_OFFSET) * hHei),
                     nextBaseR,
                     (wid * (xTex + 12.5f), (nnz / SEG_HEIGHT_OFFSET) * hHei),
                     ngR,
                     (wid * (xTex + 12.5f), 0f),
                     gR,
                     (wid * (xTex + 12f), 0f));

        var baseL = ComputeRoadPoint_(node, nWid, 90f, nTilt);
        var nextBaseL = ComputeRoadPoint_(nextNode, nnWid, 90f, nnTilt);
        AddRoadQuad_(roadSkin,
                     quadVertices,
                     baseL,
                     (wid * (xTex + 12f), (nz / SEG_HEIGHT_OFFSET) * hHei),
                     nextBaseL,
                     (wid * (xTex + 12.5f), (nnz / SEG_HEIGHT_OFFSET) * hHei),
                     ngL,
                     (wid * (xTex + 12.5f), 0f),
                     gL,
                     (wid * (xTex + 12f), 0f));
      }
    }

    if (quadVertices.Count == 0) {
      return null;
    }

    roadSkin.AddMesh().AddQuads(quadVertices).SetMaterial(roadMaterial);
    return roadModel;
  }

  /// <summary>
  ///   Computes a procedural road vertex in Fin's Y-up space matching
  ///   <c>gml_GlobalScript_build_model</c> (lengthdir offsets from track node and yaw).
  /// </summary>
  private static Vector3 ComputeRoadPoint_(
      TrackNode node,
      float distance,
      float angleOffsetDegrees,
      float gmZ) {
    var rad = (node.ForwardAngleDegrees + angleOffsetDegrees) * MathF.PI / 180f;
    var gmX = node.Translation.X + distance * MathF.Cos(rad);
    var gmY = node.Translation.Z - distance * MathF.Sin(rad);
    return new Vector3(gmX, -gmZ, gmY);
  }

  /// <summary>
  ///   Appends a flat-shaded road quad matching <c>gml_GlobalScript_build_model</c>.
  /// </summary>
  private static void AddRoadQuad_<TVertex>(
      ISkin<TVertex> skin,
      List<IReadOnlyVertex> quadVertices,
      Vector3 p0,
      (float u, float v) uv0,
      Vector3 p1,
      (float u, float v) uv1,
      Vector3 p2,
      (float u, float v) uv2,
      Vector3 p3,
      (float u, float v) uv3)
      where TVertex : INormalVertex, ISingleUvVertex {
    var normal = TriangleUtil.CalculateNormal(p0, p1, p3);
    AddTexturedQuadVertex_(skin, quadVertices, p0, uv0.u, uv0.v, normal);
    AddTexturedQuadVertex_(skin, quadVertices, p1, uv1.u, uv1.v, normal);
    AddTexturedQuadVertex_(skin, quadVertices, p2, uv2.u, uv2.v, normal);
    AddTexturedQuadVertex_(skin, quadVertices, p3, uv3.u, uv3.v, normal);
  }

  private static void AddTexturedQuadVertex_<TVertex>(
      ISkin<TVertex> skin,
      List<IReadOnlyVertex> quadVertices,
      Vector3 position,
      float u,
      float v,
      Vector3 normal)
      where TVertex : INormalVertex, ISingleUvVertex {
    var vertex = skin.AddVertex(position);
    vertex.SetUv(u, v);
    vertex.SetLocalNormal(normal);
    quadVertices.Add(vertex);
  }

  /// <summary>
  ///   Creates the barrier wall material matching <c>gml_Object_obj_track_Draw_0</c>
  ///   (clamped UV repeats with nearest filtering).
  /// </summary>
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

  /// <summary>
  ///   Generates a procedural barrier wall mesh along the track nodes matching the
  ///   barrier pass in <c>gml_GlobalScript_build_model</c> when no pre-baked
  ///   <c>*B.vbuff</c> exists.
  /// </summary>
  private static ModelImpl? BuildProceduralWallModel_(
      ISceneFileBundle fileBundle,
      IReadOnlySet<IReadOnlyStandaloneFile> fileSet,
      IReadOnlyImage railsImage,
      string railsTextureName,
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

    var wallModel = new ModelImpl { FileBundle = fileBundle, Files = fileSet };
    var wallMaterial = AddRailMaterial_(wallModel.MaterialManager,
                                        railsImage,
                                        railsTextureName);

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

  /// <summary>
  ///   Computes the top and bottom vertices of a left/right barrier edge at a track node
  ///   matching the tilted wall cross-section math in <c>gml_GlobalScript_build_model</c>.
  /// </summary>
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

  /// <summary>
  ///   Parses the <c>"Backgrounds"</c> track item matching
  ///   <c>gml_GlobalScript_import_track</c> and <c>gml_GlobalScript_draw_parallax</c>.
  /// </summary>
  private static (string? SpriteName, int XOffset, int YOffset, int XParallax, int YParallax)[]
      ParseBackgroundLayers_(TrackItem? backgroundsTrackItem) {
    if (backgroundsTrackItem?.bgindex == null) {
      return [];
    }

    var count = backgroundsTrackItem.bgindex.Length;
    var layers =
        new (string? SpriteName, int XOffset, int YOffset, int XParallax, int YParallax)[count];
    for (var i = 0; i < count; ++i) {
      var bgName = backgroundsTrackItem.bgindex[i];
      layers[i] = (
          bgName is { Length: > 0 } && bgName != "<undefined>" ? bgName : null,
          i < backgroundsTrackItem.xoff?.Length ? backgroundsTrackItem.xoff[i] : 0,
          i < backgroundsTrackItem.yoff?.Length ? backgroundsTrackItem.yoff[i] : 0,
          i < backgroundsTrackItem.xparallax?.Length ? backgroundsTrackItem.xparallax[i] : 1,
          i < backgroundsTrackItem.yparallax?.Length ? backgroundsTrackItem.yparallax[i] : 0);
    }

    return layers;
  }

  /// <summary>
  ///   Maps in-game track object names to their billboard sprite, UV flip, and vertical
  ///   offset matching <c>gml_Object_obj_sprites_Other_10</c>,
  ///   <c>gml_GlobalScript_build_arrow_buffers</c>, and each object's
  ///   <c>Create_0</c>/<c>Draw_0</c> events (returning <c>null</c> for logic-only objects
  ///   such as <c>obj_pacenote</c> and <c>obj_rally_spawn</c>).
  /// </summary>
  private static (string SpriteName, bool FlipX, float YOffset, bool AlignBottom, bool IsAnimated)?
      GetObjectVisual_(string? objectName, int timeOfDay) {
    var timeSuffix = timeOfDay switch {
        1 => "sunset",
        2 => "night",
        _ => "day",
    };

    return objectName switch {
        "obj_sign_arrowL" => ($"spr_sign_arrows_green_{timeSuffix}", true, 0f, true, true),
        "obj_sign_arrowR" => ($"spr_sign_arrows_green_{timeSuffix}", false, 0f, true, true),
        "obj_sign_arrowL_white" => ($"spr_sign_arrows_white_{timeSuffix}", true, 0f, true, true),
        "obj_sign_arrowR_white" => ($"spr_sign_arrows_white_{timeSuffix}", false, 0f, true, true),
        "obj_sign_arrowjump" => ("spr_sign_arrowsjump", false, 0f, true, true),
        "obj_sign_warning" => ($"spr_sign_warning_{timeSuffix}", false, 0f, true, true),
        "obj_cone" => ("spr_trafficCone", false, 0f, true, false),
        "obj_tires" => ("spr_obj_tirestack", false, 0f, true, false),
        "obj_beachball" => ("spr_beachball_blue", false, 300f, false, false),
        _ => null,
    };
  }

  /// <summary>
  ///   Spawns <c>StartFinishBox.obj</c> arches at <c>startpos + 10</c> and every
  ///   <c>Checkpoints</c> node matching <c>gml_Object_obj_track_Draw_0</c>.
  /// </summary>
  private static void AddStartFinishAndCheckpointArches_(
      ISceneArea finArea,
      ISceneFileBundle fileBundle,
      AssimpModelImporter importer,
      IReadOnlyTreeDirectory modelDirectory,
      IReadOnlyImage archTextureImage,
      TrackNode[] trackNodes,
      TrackPath trackPath,
      int? startPos,
      int[] checkpointIndices) {
    var (ctx, assScene) = importer.ImportScene(new AssimpModelFileBundle {
        MainFile = modelDirectory.AssertGetExistingFile("Jumbotron/StartFinishBox.obj"),
    });
    var archModel = importer.Import(fileBundle, ctx, assScene);
    var (archMaterial, archTexture) =
        archModel.MaterialManager.AddSimpleTextureMaterialFromImage(
            archTextureImage,
            "tex_startfinishbox_3");
    archMaterial.CullingMode = CullingMode.SHOW_BOTH;
    archTexture.WrapModeU = archTexture.WrapModeV = WrapMode.REPEAT;
    archTexture.MinFilter = TextureMinFilter.NEAR;
    archTexture.MagFilter = TextureMagFilter.NEAR;

    foreach (var primitive in archModel.Skin.Meshes.SelectMany(m => m.Primitives)) {
      primitive.SetMaterial(archMaterial);
    }

    AddArchBobAnimation_(archModel);

    if (startPos is { } sp) {
      AddArchNode_(finArea, trackNodes, trackPath, sp + 10, "Start/Finish", archModel);
    }

    foreach (var checkpointIndex in checkpointIndices) {
      AddArchNode_(finArea, trackNodes, trackPath, checkpointIndex, "Checkpoint", archModel);
    }
  }

  /// <summary>
  ///   Animates <c>StartFinishBox.obj</c> arches bobbing vertically matching
  ///   <c>z - 180 + dsin(obj_main.track_tt / 10) * 8</c> in
  ///   <c>gml_Object_obj_track_Draw_0</c> (3.6s period at 100 deg/s, scaled by 1/3 for
  ///   the node's 3x scale).
  /// </summary>
  private static void AddArchBobAnimation_(IModel archModel) {
    const float DURATION_SECONDS = 3.6f;
    const float FRAME_RATE = 30f;
    const int FRAME_COUNT = 108;
    const int FRAME_STEP = 4;
    const float ARCH_NODE_SCALE = 3f;
    const float WORLD_AMPLITUDE = 8f;
    const float LOCAL_AMPLITUDE = WORLD_AMPLITUDE / ARCH_NODE_SCALE;
    const float OMEGA = MathF.PI * 2f / DURATION_SECONDS;

    var bobBone = archModel.Skeleton.Root.AddChild(0, 0, 0);
    bobBone.Name = "ArchBob";
    var bobWeights =
        archModel.Skin.GetOrCreateBoneWeights(VertexSpace.RELATIVE_TO_BONE, bobBone);
    foreach (var vertex in archModel.Skin.Vertices) {
      vertex.SetBoneWeights(bobWeights);
    }

    var animation = archModel.AnimationManager.AddAnimation();
    animation.Name = "arch_bob";
    animation.FrameRate = FRAME_RATE;
    animation.FrameCount = FRAME_COUNT;
    animation.UseLoopingInterpolation = false;

    var sampleCount = FRAME_COUNT / FRAME_STEP + 1;
    var boneTracks = animation.GetOrCreateBoneTracks(bobBone);
    var translations =
        boneTracks.UseSeparateTranslationKeyframesWithTangents(0, sampleCount, 0);

    for (var frame = 0; frame <= FRAME_COUNT; frame += FRAME_STEP) {
      var t = frame / FRAME_RATE;
      var y = -LOCAL_AMPLITUDE * MathF.Sin(OMEGA * t);
      var dy = -LOCAL_AMPLITUDE * OMEGA * MathF.Cos(OMEGA * t) / FRAME_RATE;
      translations.Axes[1].SetKeyframe(frame, y, dy);
    }
  }

  /// <summary>
  ///   Places a <c>StartFinishBox.obj</c> (loaded as <c>jumbo_model</c> in
  ///   <c>gml_Object_obj_main_Create_0</c>) at a track node matching
  ///   <c>gml_Object_obj_track_Draw_0</c> (lateral offset 233, height +180, yaw n[3] - 90,
  ///   uniform scale 3).
  /// </summary>
  private static void AddArchNode_(
      ISceneArea finArea,
      TrackNode[] trackNodes,
      TrackPath trackPath,
      int nodePositionIndex,
      string name,
      IModel archModel) {
    const float ARCH_X_OFFSET = 233f;
    const float ARCH_Y_OFFSET = 180f;

    var count = trackNodes.Length;
    var index = ((nodePositionIndex % count) + count) % count;
    var node = trackNodes[index];

    var pos = trackPath.GetTranslationAtOffset(index, ARCH_X_OFFSET);
    pos.Y += ARCH_Y_OFFSET;

    var archObj = finArea.AddRootNode();
    archObj.Name = name;
    archObj.SetPosition(pos);
    archObj.SetRotationDegrees(0, node.ForwardAngleDegrees - 90f, 0);
    archObj.SetScale(3f);
    archObj.AddSceneModel(archModel);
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