using System.Numerics;

using CommunityToolkit.HighPerformance;

using fin.animation.keyframes;
using fin.color;
using fin.common;
using fin.data.dictionaries;
using fin.data.lazy;
using fin.data.queues;
using fin.image;
using fin.image.util;
using fin.io;
using fin.language.equations.fixedFunction;
using fin.math;
using fin.math.geometry;
using fin.math.matrix.four;
using fin.math.matrix.three;
using fin.math.transform;
using fin.model;
using fin.model.impl;
using fin.model.io.importers;
using fin.model.util;
using fin.util.asserts;
using fin.util.enumerables;
using fin.util.sets;
using fin.util.strings;

using LibTessDotNet;

using SixLabors.Fonts;

using vrml.schema;


namespace vrml.api;

using IndexedFaceGroup = (int coordIndex, int? texCoordIndex, int? colorIndex);

public sealed class VrmlModelImporter : IModelImporter<VrmlModelImporter, VrmlModelFileBundle> {
  public IModel Import(VrmlModelFileBundle fileBundle) {
    var wrlFile = fileBundle.WrlFile;
    using var wrlFileStream = wrlFile.OpenRead();
    var (vrmlScene, definitions) = VrmlParser.Parse(wrlFileStream);
    var fileSet = fileBundle.WrlFile.AsFileSet();
    return Import(vrmlScene, definitions, fileBundle, fileSet);
  }

  public static IModel Import(
      IGroupNode vrmlScene,
      IReadOnlyDictionary<string, INode> definitions,
      IVrmlFileBundle fileBundle,
      HashSet<IReadOnlyStandaloneFile> fileSet)
    => ImportImpl_(vrmlScene, definitions, fileBundle, fileSet);

  public static IModel ImportImpl_(
      IGroupNode vrmlScene,
      IReadOnlyDictionary<string, INode> definitions,
      IVrmlFileBundle fileBundle,
      HashSet<IReadOnlyStandaloneFile> fileSet) {
    var isbPictureNodes = new List<IIsbPictureNode>();
    var orientationInterpolatorNodes = new HashSet<OrientationInterpolatorNode>();
    var positionInterpolatorNodes = new HashSet<PositionInterpolatorNode>();
    var routeNodes = new HashSet<RouteNode>();
    var shapeHintsNodes = new HashSet<ShapeHintsNode>();
    var textNodes = new HashSet<TextNode>();
    var timeSensorNodes = new HashSet<TimeSensorNode>();
    {
      var allVrmlNodes = vrmlScene.GetAllChildren().ToArray();
      foreach (var node in allVrmlNodes) {
        switch (node) {
          case IIsbPictureNode isbPictureNode: {
              isbPictureNodes.Add(isbPictureNode);
              break;
            }
          case OrientationInterpolatorNode orientationInterpolatorNode: {
              orientationInterpolatorNodes.Add(orientationInterpolatorNode);
              break;
            }
          case PositionInterpolatorNode positionInterpolatorNode: {
              positionInterpolatorNodes.Add(positionInterpolatorNode);
              break;
            }
          case RouteNode routeNode: {
              routeNodes.Add(routeNode);
              break;
            }
          case IShapeNode shapeNode: {
              if (shapeNode.Geometry is TextNode textNode) {
                textNodes.Add(textNode);
              }
              break;
            }
          case ShapeHintsNode shapeHintsNode: {
              shapeHintsNodes.Add(shapeHintsNode);
              break;
            }
          case TimeSensorNode timeSensorNode: {
              timeSensorNodes.Add(timeSensorNode);
              break;
            }
        }
      }
    }


    var wrlFile = fileBundle.WrlFile;
    var wrlDirectory = wrlFile.AssertGetParent();
    var finModel = new ModelImpl { FileBundle = fileBundle, Files = fileSet };

    var lazyTextureDictionary
        = new LazyDictionary<(string, ITextureTransformNode?),
            IReadOnlyTexture>(tuple => {
              var (name, transformNode) = tuple;

              var imageFile = wrlDirectory.AssertGetExistingFile(name);
              fileSet.Add(imageFile);

              var finTexture
                  = finModel.MaterialManager.CreateTexture(
                      FinImage.FromFile(imageFile));
              finTexture.Name = imageFile.NameWithoutExtension.ToString();
              finTexture.WrapModeU = finTexture.WrapModeV = WrapMode.REPEAT;

              var transform = finTexture.TextureTransform;

              if (transformNode != null) {
                var center = transformNode.Center;
                if (center != null) {
                  transform.SetCenter2d(center.Value.X, center.Value.Y);
                }

                var rotation = transformNode.Rotation;
                if (rotation != null) {
                  transform.SetRotationRadians2d(rotation.Value);
                }

                var scale = transformNode.Scale;
                if (scale != null) {
                  transform.SetScale2d(scale.Value.X, scale.Value.Y);
                }

                var translation = transformNode.Translation;
                if (translation != null) {
                  transform.SetTranslation2d(translation.Value.X,
                                              translation.Value.Y);
                }
              }

              return finTexture;
            });

    var fontSize = 72f;

    var fontDictionary = new Dictionary<(Family family, Style style), Font>();
    foreach (var textNode in textNodes) {
      if (textNode.String.Count == 0) {
        continue;
      }

      var fontStyleNode = textNode.FontStyle;
      var key = (fontStyleNode.Family, fontStyleNode.Style);
      if (fontDictionary.ContainsKey(key)) {
        continue;
      }

      var baseFontName = fontStyleNode.Family switch {
        Family.SANS => "Arimo",
        Family.SERIF => "Tinos",
        Family.TYPEWRITER => "Cousine",
        _ => throw new ArgumentOutOfRangeException()
      };

      var (styleText, fontStyle) = fontStyleNode.Style switch {
        Style.BOLD                   => ("Bold", FontStyle.Bold),
        Style.BOLD_ITALIC            => ("BoldItalic", FontStyle.BoldItalic),
        Style.ITALIC                 => ("Italic", FontStyle.Italic),
        Style.PLAIN or Style.REGULAR => ("Regular", FontStyle.Regular),
      };

      fontDictionary[key] = TextImageRenderer.CreateEmbeddedFont(
          $"{baseFontName}-{styleText}.ttf",
          fontSize,
          fontStyle);
    }

    var textNodeLayouts = new Dictionary<TextNode, IReadOnlyList<TextQuadLayout_>>();
    foreach (var textNode in textNodes) {
      if (textNode.String.Count == 0) {
        continue;
      }

      var fontStyleNode = textNode.FontStyle;
      var font = fontDictionary[(fontStyleNode.Family, fontStyleNode.Style)];
      var text = string.Join('\n', textNode.String);

      if (IsSimpleHorizontalText_(textNode)) {
        var fontAlignment = fontStyleNode.MajorJustify switch {
            Justify.BEGIN or Justify.FIRST => TextHorizontalAlignment.LEFT,
            Justify.MIDDLE                 => TextHorizontalAlignment.CENTER,
            Justify.END                    => TextHorizontalAlignment.RIGHT,
        };

        var image = TextImageRenderer.RenderToImage(
            text,
            font,
            SixLabors.ImageSharp.Color.White,
            out var metrics,
            fontAlignment);

        var finTexture = finModel.MaterialManager.CreateTexture(image);
        finTexture.Name = text;

        var scale = fontStyleNode.Size / metrics.PixelsPerEm;
        var width = metrics.Width * scale;
        var height = metrics.Height * scale;
        var baselineOffset = metrics.FirstLineBaselineY * scale;

        var (minX, maxX) = fontStyleNode.MajorJustify switch {
            Justify.BEGIN or Justify.FIRST => (0f, width),
            Justify.MIDDLE                 => (-width / 2f, width / 2f),
            Justify.END                    => (-width, 0f),
        };

        var (maxY, minY) = fontStyleNode.MinorJustify switch {
            Justify.FIRST  => (baselineOffset, baselineOffset - height),
            Justify.BEGIN  => (0f, -height),
            Justify.MIDDLE => (height / 2f, -height / 2f),
            Justify.END    => (height, 0f),
        };

        textNodeLayouts[textNode] = [
            new TextQuadLayout_(
                finTexture,
                new Vector3(minX, maxY, 0),
                new Vector3(maxX, minY, 0)),
        ];
      } else {
        textNodeLayouts[textNode] = BuildAdvancedTextQuads_(
            finModel,
            textNode,
            font);
      }
    }

    var lazyMaterialDictionary
        = new LazyDictionary<(IMaterialNode material,
            IReadOnlyList<IImageTextureNode>? frames,
            ITextureTransformNode? textureTransform,
            IReadOnlyTexture? explicitTexture,
            bool isDecal,
            bool hasVertexColor,
            bool isUnlit), IMaterial>(
            tuple => {
              var (vrmlMaterial, vrmlFrames, vrmlTextureTransform,
                  finTexture, isDecal, hasVertexColor, isUnlit) = tuple;

              var color = vrmlMaterial.DiffuseColor;
              var alpha = 1 - vrmlMaterial.Transparency;

              var finMaterial
                  = finModel.MaterialManager.AddFixedFunctionMaterial();

              var equations = finMaterial.Equations;
              var colorOps = equations.ColorOps;

              if ((vrmlFrames?.Count ?? 0) > 0) {
                finTexture = lazyTextureDictionary[
                    (vrmlFrames![0].Url.ToLower(), vrmlTextureTransform)];
              }

              if (finTexture != null) {
                finMaterial.Name = finTexture.Name;
              }

              if (isUnlit) {
                IColorValue unlitColor = hasVertexColor
                    ? equations.CreateOrGetColorInput(
                        FixedFunctionSource.VERTEX_COLOR_0)
                    : equations.CreateColorConstant(
                        vrmlMaterial.EmissiveColor ?? Vector3.One);
                equations.SetOutputColorAlpha(
                    (unlitColor, equations.CreateScalarConstant(alpha)));
                finMaterial.SetDefaultAlphaCompare();
                finMaterial.IsDecal = isDecal;
                return finMaterial;
              }

              var (diffuseSurfaceColor, diffuseSurfaceAlpha)
                  = finMaterial.GenerateDiffuse(
                      (equations.CreateColorConstant(color),
                       equations.CreateScalarConstant(alpha)),
                      finTexture,
                      (hasVertexColor, false));

              IColorValue? ambientColor = vrmlMaterial.AmbientColor != null
                  ? equations.CreateColorConstant(
                      vrmlMaterial.AmbientColor.Value)
                  : colorOps.One;
              ambientColor = colorOps.MultiplyWithConstant(
                  ambientColor,
                  vrmlMaterial.AmbientIntensity);

              var hasSpecular = vrmlMaterial.SpecularColor is { } spec &&
                                spec != Vector3.Zero;
              var hasEmission = vrmlMaterial.EmissiveColor is { } emiss &&
                                emiss != Vector3.Zero;
              var outputColorAlpha = hasSpecular || hasEmission
                  ? equations.GenerateLighting(
                      (diffuseSurfaceColor, diffuseSurfaceAlpha),
                      ambientColor,
                      hasSpecular
                          ? equations.CreateColorConstant(
                              vrmlMaterial.SpecularColor!.Value)
                          : colorOps.Zero,
                      hasEmission
                          ? equations.CreateColorConstant(
                              vrmlMaterial.EmissiveColor!.Value)
                          : colorOps.Zero)
                  : equations.GenerateLighting(
                      (diffuseSurfaceColor, diffuseSurfaceAlpha),
                      ambientColor);

              equations.SetOutputColorAlpha(outputColorAlpha);

              finMaterial.SetDefaultAlphaCompare();
              finMaterial.IsDecal = isDecal;
              if (isDecal) {
                finMaterial.CullingMode = CullingMode.SHOW_FRONT_ONLY;
              }

              return finMaterial;
            });

    var finSkeleton = finModel.Skeleton;
    var finSkin = finModel.Skin;

    var vertexOrdering = shapeHintsNodes.SingleOrDefault()?.VertexOrdering ??
                         VertexOrder.COUNTER_CLOCKWISE;

    const float ANIMATION_FRAME_RATE = 30f;

    var animatedPictureNodes = isbPictureNodes
        .Where(p => GetActivePictureFrameCount_(p) > 1)
        .ToArray();
    var hasBoneAnimations = orientationInterpolatorNodes.Any() ||
                            positionInterpolatorNodes.Any();

    var maxCycleInterval =
        timeSensorNodes.Select(t => t.CycleInterval).MaxOrDefault();
    if (maxCycleInterval <= 0) {
      maxCycleInterval = 1;
    }

    IModelAnimation? animation = null;
    if (hasBoneAnimations || animatedPictureNodes.Length > 0) {
      animation = finModel.AnimationManager.AddAnimation();
      animation.FrameRate = ANIMATION_FRAME_RATE;
      animation.FrameCount =
          Math.Max(1, (int) MathF.Round(ANIMATION_FRAME_RATE * maxCycleInterval));
      if (!hasBoneAnimations && animatedPictureNodes.Length == 1) {
        animation.Name = animatedPictureNodes[0].DefName ??
                         animatedPictureNodes[0].Frames[0].Url;
      }
    }

    if (animation != null && animatedPictureNodes.Length > 0) {
      var timerByPictureSwitchTarget = new Dictionary<string, TimeSensorNode>();
      foreach (var routeNode in routeNodes) {
        if (routeNode.Dst.TryRemoveEnd(".switchTime", out var pictureName) &&
            routeNode.Src.TryRemoveEnd(".fraction_changed", out var timerName) &&
            definitions.TryGetValue(timerName, out var timerDef) &&
            timerDef is TimeSensorNode timer) {
          timerByPictureSwitchTarget[pictureName] = timer;
        }
      }

      foreach (var pictureNode in animatedPictureNodes) {
        var activeCount = GetActivePictureFrameCount_(pictureNode);
        var frameTextures = new IReadOnlyTexture[activeCount];
        for (var i = 0; i < activeCount; ++i) {
          frameTextures[i] = lazyTextureDictionary[
              (pictureNode.Frames[i].Url.ToLower(), null)];
        }

        var baseTexture = frameTextures[0];
        var sequence = BuildPictureFrameSequence_(frameTextures,
                                                  pictureNode.PlayOrder);

        var cycleSeconds = pictureNode.DefName != null &&
                           timerByPictureSwitchTarget.TryGetValue(
                               pictureNode.DefName,
                               out var timer) &&
                           timer.CycleInterval > 0
            ? timer.CycleInterval
            : maxCycleInterval;
        var cycleFrameCount = Math.Max(
            sequence.Length,
            (int) MathF.Round(ANIMATION_FRAME_RATE * cycleSeconds));

        var textureTracks = animation.AddTextureTracks(baseTexture);
        var flipbookSwapKeyframes = textureTracks.UseFlipbookSwapKeyframes(
            sequence.Length,
            cycleFrameCount);
        for (var i = 0; i < sequence.Length; ++i) {
          var keyframeFrame =
              i * ((float) cycleFrameCount / sequence.Length);
          flipbookSwapKeyframes.Add(
              new Keyframe<IReadOnlyTexture?>(keyframeFrame, sequence[i]));
        }
      }
    }

    var translationTracksByName = new Dictionary<string, IBoneTracks>();
    var rotationTracksByName = new Dictionary<string, IBoneTracks>();
    var translationBoneNames = new HashSet<string?>();
    var rotationBoneNames = new HashSet<string?>();
    foreach (var routeNode in routeNodes) {
      if (routeNode.Dst.TryRemoveEnd(".translation",
                                     out var translationBoneName)) {
        translationBoneNames.Add(translationBoneName);
      }

      if (routeNode.Dst.TryRemoveEnd(".rotation", out var rotationBoneName)) {
        rotationBoneNames.Add(rotationBoneName);
      }
    }

    var nodeQueue = new FinTuple2Queue<INode, IBone>(
        vrmlScene.Children.Select(n => (n, finSkeleton.Root)));
    while (nodeQueue.TryDequeue(out var vrmlNode, out var finParentBone)) {
      var finBone = finParentBone;

      if (vrmlNode is ITransform transform) {
        // T × C × R × SR × S × -SR × -C
        var translation = transform.Translation;
        var isTranslationBone
            = translationBoneNames.Contains(transform.DefName);
        if (!translation.IsRoughly0() || isTranslationBone) {
          var translationBone
              = finBone = finBone.AddChild(transform.Translation);
          if (isTranslationBone) {
            var translationTracks =
                animation.GetOrCreateBoneTracks(translationBone);
            translationTracksByName[transform.DefName!] = translationTracks;
          }
        }

        var center = transform.Center;
        if (center != null && !center.Value.IsRoughly0()) {
          finBone = finBone.AddChild(center.Value);
        }

        var rotation = transform.Rotation;
        var isRotationBone
            = rotationBoneNames.Contains(transform.DefName);
        if ((rotation != null && rotation != Quaternion.Identity) ||
            isRotationBone) {
          var rotationBone = finBone = finBone.AddChild(Vector3.Zero);
          rotationBone.Transform.SetRotation(
              rotation ?? Quaternion.Identity);
          if (isRotationBone) {
            var rotationTracks = animation.GetOrCreateBoneTracks(rotationBone);
            rotationTracksByName[transform.DefName!] = rotationTracks;
          }
        }

        var scaleOrientation = transform.ScaleOrientation;
        if (scaleOrientation != null &&
            scaleOrientation != Quaternion.Identity) {
          finBone = finBone.AddChild(Vector3.Zero);
          finBone.Transform.SetRotation(scaleOrientation.Value);
        }

        var scale = transform.Scale;
        if (scale != null && !scale.Value.IsRoughly1()) {
          finBone = finBone.AddChild(Vector3.Zero);
          finBone.Transform.SetScale(scale.Value);
        }

        if (scaleOrientation != null &&
            scaleOrientation != Quaternion.Identity) {
          finBone = finBone.AddChild(
              FinMatrix4x4Util.FromRotation(scaleOrientation.Value)
                              .InvertInPlace());
        }

        if (center != null && !center.Value.IsRoughly0()) {
          finBone = finBone.AddChild(-center.Value);
        }
      }

      switch (vrmlNode) {
        case IIsbPictureNode pictureNode: {
            var finMaterial = lazyMaterialDictionary[
                (new MaterialNode(), pictureNode.Frames, null, null, false, false, false)];

            var vtx0 = finSkin.AddVertex(0, 0, 1);
            vtx0.SetUv(0, 1 - 0);
            var vtx1 = finSkin.AddVertex(1, 0, 1);
            vtx1.SetUv(1, 1 - 0);
            var vtx2 = finSkin.AddVertex(1, 1, 1);
            vtx2.SetUv(1, 1 - 1);
            var vtx3 = finSkin.AddVertex(0, 1, 1);
            vtx3.SetUv(0, 1 - 1);

            if (finBone != finSkeleton.Root) {
              var boneWeights = finSkin.GetOrCreateBoneWeights(
                  VertexSpace.RELATIVE_TO_BONE,
                  finBone);

              vtx0.SetBoneWeights(boneWeights);
              vtx1.SetBoneWeights(boneWeights);
              vtx2.SetBoneWeights(boneWeights);
              vtx3.SetBoneWeights(boneWeights);
            }

            var finMesh = finSkin.AddMesh();
            var finPrimitive = finMesh.AddQuads([vtx0, vtx1, vtx2, vtx3]);
            finPrimitive.SetVertexOrder(VertexOrder.COUNTER_CLOCKWISE);
            finPrimitive.SetMaterial(finMaterial);

            AddFaceNormal_([vtx0, vtx1, vtx2, vtx3], finPrimitive.VertexOrder);

            break;
          }
        case IShapeNode shapeNode: {
            var geometry = shapeNode.Geometry;
            if (geometry is TextNode { String: { Count: 0 } }) {
              continue;
            }

            var hasVertexColor =
                (shapeNode.Geometry as IndexedFaceSetNode)?.Color != null ||
                (shapeNode.Geometry as IndexedLineSetNode)?.Color != null;

            var finMesh = finSkin.AddMesh();

            if (geometry is TextNode textNode) {
              if (textNodeLayouts.TryGetValue(textNode, out var layouts)) {
                var boneWeights = finBone != finSkeleton.Root
                    ? finSkin.GetOrCreateBoneWeights(
                        VertexSpace.RELATIVE_TO_BONE,
                        finBone)
                    : null;
                foreach (var layout in layouts) {
                  var textMaterial = lazyMaterialDictionary[
                      (shapeNode.Appearance.Material,
                       null,
                       null,
                       layout.Texture,
                       true,
                       false,
                       false)];
                  AddTextQuads_(finMesh,
                                finSkin,
                                layout.Point1,
                                layout.Point2,
                                textMaterial,
                                boneWeights);
                }
              }

              break;
            }

            var isUnlit = geometry is IndexedLineSetNode;
            var finMaterial = lazyMaterialDictionary[
                (shapeNode.Appearance.Material,
                 shapeNode.Appearance.Texture != null
                     ? [shapeNode.Appearance.Texture]
                     : null,
                 shapeNode.Appearance.TextureTransform,
                 null,
                 false,
                 hasVertexColor,
                 isUnlit)];

            switch (geometry) {
              case BoxNode boxNode: {
                  var boneWeights = finBone != finSkeleton.Root
                      ? finSkin.GetOrCreateBoneWeights(
                          VertexSpace.RELATIVE_TO_BONE,
                          finBone)
                      : null;
                  AddBox_(finMesh,
                          finSkin,
                          boxNode.Size,
                          finMaterial,
                          boneWeights);
                  break;
                }
              case IndexedFaceSetNode indexedFaceSetNode: {
                  foreach (var faceVertices in GetIndexFaceSetCoordGroups_(
                               indexedFaceSetNode)) {
                    var boneWeights = finBone != finSkeleton.Root
                        ? finSkin.GetOrCreateBoneWeights(
                            VertexSpace.RELATIVE_TO_BONE,
                            finBone)
                        : null;

                    var finVertices = new List<INormalVertex>();
                    foreach (var vrmlVertex in faceVertices) {
                      var (coordIndex, texCoordIndex, colorIndex) = vrmlVertex;

                      var coord = indexedFaceSetNode.Coord.Point[coordIndex];
                      var texCoord = texCoordIndex != null
                          ? indexedFaceSetNode.TexCoord?.Point[texCoordIndex.Value]
                          : null;
                      var color = colorIndex != null
                          ? indexedFaceSetNode.Color?.Color[colorIndex.Value]
                          : null;

                      var finVertex = finSkin.AddVertex(coord);
                      if (texCoord != null) {
                        finVertex.SetUv(texCoord.Value.X, 1 - texCoord.Value.Y);
                      }

                      if (color != null) {
                        var finColor = FinColor.FromRgbFloats(color.Value.X,
                          color.Value.Y,
                          color.Value.Z);
                        finVertex.SetColor(finColor);
                      }

                      if (boneWeights != null) {
                        finVertex.SetBoneWeights(boneWeights);
                      }

                      finVertices.Add(finVertex);
                    }

                    finMesh
                        .AddNgon(finSkin, finVertices, vertexOrdering)
                        ?.SetMaterial(finMaterial);
                  }

                  break;
                }
              case IndexedLineSetNode indexedLineSetNode: {
                  var boneWeights = finBone != finSkeleton.Root
                      ? finSkin.GetOrCreateBoneWeights(
                          VertexSpace.RELATIVE_TO_BONE,
                          finBone)
                      : null;
                  var colorPerVertex = indexedLineSetNode.ColorPerVertex ?? true;
                  var primitiveIndex = 0;

                  foreach (var lineGroup in
                           indexedLineSetNode.CoordIndex
                               .Select(idx => idx == -1 ? (int?) null : idx)
                               .SplitByNull()) {
                    if (lineGroup.Length < 2) {
                      ++primitiveIndex;
                      continue;
                    }

                    var finVertices = new List<INormalVertex>(lineGroup.Length);
                    for (var li = 0; li < lineGroup.Length; ++li) {
                      var coordIdx = lineGroup[li];
                      var coord = indexedLineSetNode.Coord.Point[coordIdx];
                      var finVertex = finSkin.AddVertex(coord);

                      if (indexedLineSetNode.Color != null) {
                        var colorIdx = colorPerVertex
                            ? (indexedLineSetNode.ColorIndex != null
                                ? indexedLineSetNode.ColorIndex[coordIdx]
                                : coordIdx)
                            : (indexedLineSetNode.ColorIndex != null
                                ? indexedLineSetNode.ColorIndex[primitiveIndex]
                                : primitiveIndex);
                        var c = indexedLineSetNode.Color.Color[colorIdx];
                        finVertex.SetColor(
                            FinColor.FromRgbFloats(c.X, c.Y, c.Z));
                      }

                      if (boneWeights != null) {
                        finVertex.SetBoneWeights(boneWeights);
                      }

                      finVertices.Add(finVertex);
                    }

                    finMesh.AddLineStrip(finVertices)
                           ?.SetMaterial(finMaterial);
                    ++primitiveIndex;
                  }

                  break;
                }
              case SphereNode sphereNode: {
                  finMesh.AddSimpleSphere(finSkin,
                                          Vector3.Zero,
                                          sphereNode.Radius,
                                          8,
                                          finMaterial,
                                          finBone);
                  break;
                }
            }

            break;
          }
      }

      if (vrmlNode is IGroupNode groupNode) {
        nodeQueue.Enqueue(groupNode.Children.Select(n => (n, finBone)));
      }
    }

    foreach (var routeNode in routeNodes) {
      if (!routeNode.Src.TryRemoveEnd(".value_changed", out var srcName)) {
        continue;
      }

      if (routeNode.Dst.TryRemoveEnd(".translation",
                                     out var translationBoneName)) {
        var translationTracks = translationTracksByName[translationBoneName]
            .UseCombinedTranslationKeyframes();
        var srcNode = definitions[srcName];
        var positionInterpolator
            = srcNode.AssertAsA<PositionInterpolatorNode>();
        foreach (var (frame, value) in positionInterpolator.Keyframes) {
          translationTracks.Add(
              new Keyframe<Vector3>(animation.FrameCount * frame, value));
        }
      }

      if (routeNode.Dst.TryRemoveEnd(".rotation", out var rotationBoneName)) {
        var rotationTracks = rotationTracksByName[rotationBoneName]
            .UseCombinedQuaternionKeyframes();
        var srcNode = definitions[srcName];
        var orientationInterpolator
            = srcNode.AssertAsA<OrientationInterpolatorNode>();
        foreach (var (frame, value) in orientationInterpolator.Keyframes) {
          rotationTracks.Add(
              new Keyframe<Quaternion>(animation.FrameCount * frame, value));
        }
      }
    }

    return finModel;
  }

  private static IEnumerable<IndexedFaceGroup[]> GetIndexFaceSetCoordGroups_(
      IndexedFaceSetNode indexedFaceSetNode) {
    foreach (var indexedFaceSetGroup in GetIndexFaceSetCoords_(
                     indexedFaceSetNode)
                 .SplitByNull()) {
      if (indexedFaceSetGroup.Length == 0) {
        continue;
      }

      yield return indexedFaceSetGroup;
    }
  }

  private static IEnumerable<IndexedFaceGroup?> GetIndexFaceSetCoords_(
      IndexedFaceSetNode indexedFaceSetNode) {
    var colorPerVertex = indexedFaceSetNode.ColorPerVertex ?? true;
    var coordIndex = indexedFaceSetNode.CoordIndex;
    var texCoordIndex = indexedFaceSetNode.TexCoordIndex;

    var primitiveIndex = 0;
    for (var i = 0; i < indexedFaceSetNode.CoordIndex.Count; ++i) {
      if (coordIndex[i] == -1) {
        primitiveIndex++;
        yield return null;
      } else {
        yield return (coordIndex[i],
                      texCoordIndex?[i],
                      !colorPerVertex ? primitiveIndex : null);
      }
    }
  }

  private static void AddFaceNormal_(IReadOnlyList<INormalVertex> vertices,
                                     VertexOrder vertexOrder) {
    var a = vertices[0].LocalPosition;
    var b = vertices[1].LocalPosition;
    var c = vertices[2].LocalPosition;

    var normal = TriangleUtil.CalculateNormal(a, b, c);
    if (vertexOrder == VertexOrder.CLOCKWISE) {
      normal *= -1;
    }

    foreach (var vertex in vertices) {
      vertex.SetLocalNormal(normal);
    }
  }

  private readonly record struct TextQuadLayout_(
      IReadOnlyTexture Texture,
      Vector3 Point1,
      Vector3 Point2);

  private static bool IsSimpleHorizontalText_(TextNode textNode) {
    var fs = textNode.FontStyle;
    if (fs is not {
            Horizontal: true,
            LeftToRight: true,
            TopToBottom: true,
            Spacing: 1f,
        }) {
      return false;
    }

    if (textNode.MaxExtent > 0f) {
      return false;
    }

    return !textNode.Length.Any(l => l > 0f);
  }

  private static IReadOnlyList<TextQuadLayout_> BuildAdvancedTextQuads_(
      IModel finModel,
      TextNode textNode,
      SixLabors.Fonts.Font font) {
    var fs = textNode.FontStyle;
    var size = fs.Size > 0f ? fs.Size : 1f;
    var step = size * fs.Spacing;
    var strings = textNode.String;

    var items = new List<(IReadOnlyTexture Tex, float MinX, float MaxX,
        float MinY, float MaxY)>();

    if (fs.Horizontal) {
      var rawTop = float.MinValue;
      var rawBottom = float.MaxValue;
      var rendered = new List<(IReadOnlyTexture Tex, float MinX, float MaxX,
          float MinY, float MaxY)>();

      for (var i = 0; i < strings.Count; ++i) {
        var baselineY = fs.TopToBottom ? -i * step : i * step;
        var rawLine = strings[i];
        var lineText = fs.LeftToRight ? rawLine : ReverseRunes_(rawLine);
        if (string.IsNullOrWhiteSpace(lineText)) {
          continue;
        }

        var image = TextImageRenderer.RenderToImage(
            lineText,
            font,
            SixLabors.ImageSharp.Color.White,
            out var metrics,
            TextHorizontalAlignment.LEFT);
        var finTexture = finModel.MaterialManager.CreateTexture(image);
        finTexture.Name = lineText;

        var emScale = size / metrics.PixelsPerEm;
        var natW = metrics.Width * emScale;
        var natH = metrics.Height * emScale;
        var baselineOffset = metrics.FirstLineBaselineY * emScale;

        var targetW = ApplyExtentLimits_(natW, textNode, i);
        var (minX, maxX) =
            ResolveMajorRange_(targetW, fs.MajorJustify, fs.LeftToRight);

        var maxY = baselineY + baselineOffset;
        var minY = maxY - natH;
        rawTop = MathF.Max(rawTop, maxY);
        rawBottom = MathF.Min(rawBottom, minY);

        rendered.Add((finTexture, minX, maxX, minY, maxY));
      }

      if (rendered.Count == 0) {
        return [];
      }

      var minorDirPositive = !fs.TopToBottom;
      var yShift = fs.MinorJustify switch {
          Justify.FIRST  => 0f,
          Justify.BEGIN  => -(minorDirPositive ? rawBottom : rawTop),
          Justify.END    => -(minorDirPositive ? rawTop : rawBottom),
          Justify.MIDDLE => -(rawTop + rawBottom) * 0.5f,
      };

      foreach (var (tex, minX, maxX, minY, maxY) in rendered) {
        items.Add((tex, minX, maxX, minY + yShift, maxY + yShift));
      }
    } else {
      var rawMinX = float.MaxValue;
      var rawMaxX = float.MinValue;
      var rendered = new List<(IReadOnlyTexture Tex, float MinX, float MaxX,
          float MinY, float MaxY)>();

      for (var i = 0; i < strings.Count; ++i) {
        var rawCol = strings[i];
        var colText = fs.TopToBottom ? rawCol : ReverseRunes_(rawCol);
        if (string.IsNullOrWhiteSpace(colText)) {
          continue;
        }

        var image = TextImageRenderer.RenderVerticalColumnToImage(
            colText,
            font,
            SixLabors.ImageSharp.Color.White,
            out var metrics);
        var finTexture = finModel.MaterialManager.CreateTexture(image);
        finTexture.Name = colText;

        var emScale = size / metrics.PixelsPerEm;
        var natW = metrics.Width * emScale;
        var natH = metrics.Height * emScale;

        var targetH = ApplyExtentLimits_(natH, textNode, i);
        var (minY, maxY) =
            ResolveMajorRange_(targetH, fs.MajorJustify, !fs.TopToBottom);

        float minX, maxX;
        if (fs.LeftToRight) {
          minX = i * step;
          maxX = minX + natW;
        } else {
          maxX = -i * step;
          minX = maxX - natW;
        }

        rawMinX = MathF.Min(rawMinX, minX);
        rawMaxX = MathF.Max(rawMaxX, maxX);
        rendered.Add((finTexture, minX, maxX, minY, maxY));
      }

      if (rendered.Count == 0) {
        return [];
      }

      var minorDirPositive = fs.LeftToRight;
      var xShift = fs.MinorJustify switch {
          Justify.FIRST or Justify.BEGIN =>
              -(minorDirPositive ? rawMinX : rawMaxX),
          Justify.END    => -(minorDirPositive ? rawMaxX : rawMinX),
          Justify.MIDDLE => -(rawMinX + rawMaxX) * 0.5f,
      };

      foreach (var (tex, minX, maxX, minY, maxY) in rendered) {
        items.Add((tex, minX + xShift, maxX + xShift, minY, maxY));
      }
    }

    return items
           .Select(item => new TextQuadLayout_(
                       item.Tex,
                       new Vector3(item.MinX, item.MaxY, 0),
                       new Vector3(item.MaxX, item.MinY, 0)))
           .ToArray();
  }

  private static float ApplyExtentLimits_(
      float naturalExtent,
      TextNode textNode,
      int index) {
    var extent = naturalExtent;
    var specified = index < textNode.Length.Count ? textNode.Length[index] : 0f;
    if (specified > 0f) {
      extent = specified;
    }

    if (textNode.MaxExtent > 0f && extent > textNode.MaxExtent) {
      extent = textNode.MaxExtent;
    }

    return extent;
  }

  private static (float Min, float Max) ResolveMajorRange_(
      float extent,
      Justify majorJustify,
      bool positiveDirection)
    => majorJustify switch {
        Justify.BEGIN or Justify.FIRST =>
            positiveDirection ? (0f, extent) : (-extent, 0f),
        Justify.MIDDLE => (-extent * 0.5f, extent * 0.5f),
        Justify.END =>
            positiveDirection ? (-extent, 0f) : (0f, extent),
    };

  private static int GetActivePictureFrameCount_(IIsbPictureNode pictureNode)
    => pictureNode.FrameCount > 0
        ? Math.Min(pictureNode.FrameCount, pictureNode.Frames.Count)
        : pictureNode.Frames.Count;

  private static IReadOnlyTexture[] BuildPictureFrameSequence_(
      IReadOnlyTexture[] frames,
      IsbPlayOrder playOrder) {
    return playOrder switch {
        IsbPlayOrder.BACKWARD => frames.Reverse().ToArray(),
        IsbPlayOrder.PING_PONG when frames.Length > 2 => [
            ..frames,
            ..frames.Skip(1).Take(frames.Length - 2).Reverse(),
        ],
        _ => frames,
    };
  }

  private static string ReverseRunes_(string text)
    => string.Concat(text.EnumerateRunes().Reverse().Select(r => r.ToString()));

  private static void AddCcwQuad_<TVertex>(
      IMesh finMesh,
      ISkin<TVertex> finSkin,
      in Vector3 ul,
      in Vector3 ur,
      in Vector3 lr,
      in Vector3 ll,
      IReadOnlyMaterial material,
      IBoneWeights? boneWeights)
      where TVertex : INormalVertex, ISingleUvVertex {
    var normal = TriangleUtil.CalculateNormal(ul, ll, lr);

    var vUl = finSkin.AddVertex(ul);
    vUl.SetUv(0, 0);
    vUl.SetLocalNormal(normal);

    var vLl = finSkin.AddVertex(ll);
    vLl.SetUv(0, 1);
    vLl.SetLocalNormal(normal);

    var vLr = finSkin.AddVertex(lr);
    vLr.SetUv(1, 1);
    vLr.SetLocalNormal(normal);

    var vUr = finSkin.AddVertex(ur);
    vUr.SetUv(1, 0);
    vUr.SetLocalNormal(normal);

    if (boneWeights != null) {
      vUl.SetBoneWeights(boneWeights);
      vLl.SetBoneWeights(boneWeights);
      vLr.SetBoneWeights(boneWeights);
      vUr.SetBoneWeights(boneWeights);
    }

    finMesh.AddQuads(vUl, vLl, vLr, vUr)
           .SetMaterial(material)
           .SetVertexOrder(VertexOrder.COUNTER_CLOCKWISE);
  }

  private static void AddTextQuads_<TVertex>(
      IMesh finMesh,
      ISkin<TVertex> finSkin,
      in Vector3 topLeft,
      in Vector3 bottomRight,
      IReadOnlyMaterial material,
      IBoneWeights? boneWeights)
      where TVertex : INormalVertex, ISingleUvVertex {
    var ur = new Vector3(bottomRight.X, topLeft.Y, 0);
    var ll = new Vector3(topLeft.X, bottomRight.Y, 0);

    // Front (+Z) face
    AddCcwQuad_(finMesh, finSkin, topLeft, ur, bottomRight, ll, material, boneWeights);

    // Back (-Z) face for two-sided VRML Text visibility (with flipped UVs)
    var bUl = finSkin.AddVertex(ur);
    bUl.SetUv(1, 0);
    bUl.SetLocalNormal(new Vector3(0, 0, -1));

    var bLl = finSkin.AddVertex(bottomRight);
    bLl.SetUv(1, 1);
    bLl.SetLocalNormal(new Vector3(0, 0, -1));

    var bLr = finSkin.AddVertex(ll);
    bLr.SetUv(0, 1);
    bLr.SetLocalNormal(new Vector3(0, 0, -1));

    var bUr = finSkin.AddVertex(topLeft);
    bUr.SetUv(0, 0);
    bUr.SetLocalNormal(new Vector3(0, 0, -1));

    if (boneWeights != null) {
      bUl.SetBoneWeights(boneWeights);
      bLl.SetBoneWeights(boneWeights);
      bLr.SetBoneWeights(boneWeights);
      bUr.SetBoneWeights(boneWeights);
    }

    finMesh.AddQuads(bUl, bLl, bLr, bUr)
           .SetMaterial(material)
           .SetVertexOrder(VertexOrder.COUNTER_CLOCKWISE);
  }

  private static void AddBox_<TVertex>(
      IMesh finMesh,
      ISkin<TVertex> finSkin,
      in Vector3 size,
      IReadOnlyMaterial material,
      IBoneWeights? boneWeights)
      where TVertex : INormalVertex, ISingleUvVertex {
    var hx = size.X * 0.5f;
    var hy = size.Y * 0.5f;
    var hz = size.Z * 0.5f;

    // Front (+Z)
    AddCcwQuad_(finMesh, finSkin,
                new(-hx, hy, hz), new(hx, hy, hz),
                new(hx, -hy, hz), new(-hx, -hy, hz),
                material, boneWeights);
    // Back (-Z)
    AddCcwQuad_(finMesh, finSkin,
                new(hx, hy, -hz), new(-hx, hy, -hz),
                new(-hx, -hy, -hz), new(hx, -hy, -hz),
                material, boneWeights);
    // Right (+X)
    AddCcwQuad_(finMesh, finSkin,
                new(hx, hy, hz), new(hx, hy, -hz),
                new(hx, -hy, -hz), new(hx, -hy, hz),
                material, boneWeights);
    // Left (-X)
    AddCcwQuad_(finMesh, finSkin,
                new(-hx, hy, -hz), new(-hx, hy, hz),
                new(-hx, -hy, hz), new(-hx, -hy, -hz),
                material, boneWeights);
    // Top (+Y)
    AddCcwQuad_(finMesh, finSkin,
                new(-hx, hy, -hz), new(hx, hy, -hz),
                new(hx, hy, hz), new(-hx, hy, hz),
                material, boneWeights);
    // Bottom (-Y)
    AddCcwQuad_(finMesh, finSkin,
                new(-hx, -hy, hz), new(hx, -hy, hz),
                new(hx, -hy, -hz), new(-hx, -hy, -hz),
                material, boneWeights);
  }
}