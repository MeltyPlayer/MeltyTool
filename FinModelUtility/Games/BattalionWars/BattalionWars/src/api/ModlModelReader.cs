using System.Collections.Concurrent;
using System.Drawing;
using System.Numerics;

using fin.animation.keyframes;
using fin.color;
using fin.data.dictionaries;
using fin.data.lazy;
using fin.data.parallel;
using fin.data.queues;
using fin.image;
using fin.image.util;
using fin.io;
using fin.language.equations.fixedFunction;
using fin.language.equations.fixedFunction.util;
using fin.model;
using fin.model.impl;
using fin.model.io.importers;
using fin.model.util;
using fin.util.enumerables;

using gx;

using modl.schema.anim;
using modl.schema.anim.bw1;
using modl.schema.anim.bw2;
using modl.schema.modl;
using modl.schema.modl.bw1;
using modl.schema.modl.bw1.node;
using modl.schema.modl.bw2;
using modl.schema.modl.common;
using modl.schema.res.texr;

using schema.binary;


namespace modl.api;

public sealed class ModlModelImporter : IModelImporter<ModlModelImporter, ModlModelFileBundle> {
  public IModel Import(ModlModelFileBundle modelFileBundle)
    => this.Import(modelFileBundle,
                   modelFileBundle.ModlFile,
                   modelFileBundle.AnimFiles?.ToArray(),
                   modelFileBundle.GameVersion);

  public IModel Import(
      ModlModelFileBundle modelFileBundle,
      IReadOnlyTreeFile modlFile,
      IList<IReadOnlyTreeFile>? animFiles,
      GameVersion gameVersion)
    => this.Import(modelFileBundle,
                   modlFile,
                   animFiles,
                   gameVersion,
                   out _);

  public IModel Import(
      ModlModelFileBundle modelFileBundle,
      IReadOnlyTreeFile modlFile,
      IList<IReadOnlyTreeFile>? animFiles,
      GameVersion gameVersion,
      out modl.schema.modl.IModl bwModel)
    => this.ImportWithCaches(modelFileBundle,
                               modlFile,
                               animFiles,
                               gameVersion,
                               null,
                               null,
                               out bwModel);

  internal IModel ImportWithCaches(
      ModlModelFileBundle? modelFileBundle,
      IReadOnlyTreeFile modlFile,
      IList<IReadOnlyTreeFile>? animFiles,
      GameVersion gameVersion,
      TexrFileLookup? texrFileLookup,
      ConcurrentDictionary<IReadOnlyTreeFile, Lazy<IAnim>>? animCache,
      out modl.schema.modl.IModl bwModel) {
    var flipSign = ModlFlags.FLIP_HORIZONTALLY ? -1 : 1;

    using var br = new SchemaBinaryReader(modlFile.OpenRead(),
                                          Endianness.BigEndian);
    bwModel = gameVersion switch {
        GameVersion.BW1 => (IModl) br.ReadNew<Bw1Modl>(),
        GameVersion.BW2 => br.ReadNew<Bw2Modl>(),
        _               => throw new ArgumentOutOfRangeException(nameof(gameVersion), gameVersion, null)
    };

    var files = modlFile.Yield()
                        .ConcatIfNonnull(animFiles)
                        .ToHashSet<IReadOnlyStandaloneFile>();
    var model = new ModelImpl {
        FileBundle = modelFileBundle,
        Files = files,
    };
    var finMesh = model.Skin.AddMesh();

    var finBones = new IBone[bwModel.Nodes.Count];
    var finBonesByModlNode = new Dictionary<IBwNode, IBone>();
    var finBonesByIdentifier = new Dictionary<string, List<IBone>>();

    var levelDir = modlFile.AssertGetParent();
    var baseLevelDir = levelDir.AssertGetParent();
    texrFileLookup ??= new TexrFileLookup();

    var textureImagesByName
        = ParallelUtil.ToDictionaryParallelized(
            bwModel.Nodes.Where(n => !n.IsHidden)
                   .SelectMany(n => n.Materials)
                   .SelectMany(m => m.Texture1.Yield().Concat(m.Texture2))
                   .Where(t => t != "")
                   .Distinct(StringComparer.OrdinalIgnoreCase)
                   .ToArray(),
            textureName => textureName,
            textureName => {
              var textureFile = texrFileLookup.Find(textureName,
                                                    levelDir,
                                                    baseLevelDir);
              if (textureFile != null) {
                lock (files) {
                  files.Add(textureFile);
                }
                var texr = gameVersion == GameVersion.BW2
                    ? (ITexr) textureFile.ReadNew<Gtxd>()
                    : textureFile.ReadNew<Text>();
                return texr.Image;
              }

              return FinImage.Create1x1FromColor(Color.Magenta);
            },
            StringComparer.OrdinalIgnoreCase);

    {
      var nodeQueue =
          new FinTuple2Queue<IBone, ushort>((model.Skeleton.Root, 0));

      while (nodeQueue.TryDequeue(out var parentFinBone,
                                  out var modlNodeId)) {
        var modlNode = bwModel.Nodes[modlNodeId];

        var transform = modlNode.Transform;
        var bonePosition = transform.Position;

        // TODO: This is a major, dumb hack to fix alignment of the rig with vertices for a single model.
        // It seems like this might be possible to fix by using the inverse binding matrices from RNOD matrices?
        if (gameVersion == GameVersion.BW2 &&
            modlFile.Name is "SG_HI_LOD.modl" &&
            modlNodeId == 0) {
          bonePosition.Z = 0;
        }

        var modlRotation = transform.Rotation;
        var rotation = new Quaternion(
            flipSign * modlRotation.X,
            modlRotation.Y,
            modlRotation.Z,
            flipSign * modlRotation.W);

        var finBone = parentFinBone.AddChild(flipSign * bonePosition.X,
                                             bonePosition.Y,
                                             bonePosition.Z);
        finBone.Transform.LocalRotation = rotation;

        var identifier = modlNode.GetIdentifier();
        finBone.Name = identifier;
        finBones[modlNodeId] = finBone;
        finBonesByModlNode[modlNode] = finBone;
        if (!finBonesByIdentifier.TryGetValue(identifier, out var matchingBones)) {
          finBonesByIdentifier[identifier] = matchingBones = [];
        }
        matchingBones.Add(finBone);

        if (bwModel.CnctParentToChildren.TryGetList(
                modlNodeId,
                out var modlChildIds)) {
          nodeQueue.Enqueue(
              modlChildIds!.Select(modlChildId => (finBone, modlChildId)));
        }
      }

      foreach (var animFile in animFiles ?? Array.Empty<IReadOnlyTreeFile>()) {
        AddAnimFileToModel_(model,
                            animFile,
                            gameVersion,
                            flipSign,
                            finBonesByIdentifier,
                            animCache);
      }

      var lazyBw2Textures =
          new LazyCaseInvariantStringDictionary<IReadOnlyTexture>(
              textureName => {
                var image = textureImagesByName[textureName];

                var finTexture = model.MaterialManager.CreateTexture(image);
                finTexture.Name = textureName;

                // TODO: Need to handle wrapping
                finTexture.WrapModeU = WrapMode.REPEAT;
                finTexture.WrapModeV = WrapMode.REPEAT;

                return finTexture;
              });

      var lazyBw2Materials
          = new LazyCaseInvariantStringDictionary<IReadOnlyMaterial>(
              texture1Name => {
                var finTexture = lazyBw2Textures[texture1Name];
                return model.MaterialManager.AddTextureMaterial(finTexture);
              });

      var lazyBw1Textures = new LazyDictionary<Bw1TextureKey, IReadOnlyTexture>(
          key => {
            var image = textureImagesByName[key.TextureName];

            var finTexture = model.MaterialManager.CreateTexture(image);
            finTexture.Name = key.TextureName;
            finTexture.WrapModeU = key.WrapModeU;
            finTexture.WrapModeV = key.WrapModeV;
            finTexture.UvType = key.UvType;

            return finTexture;
          });

      var gxFixedFunctionBlending = new GxFixedFunctionBlending();
      var lazyBw1Materials = new LazyDictionary<Bw1MaterialKey, IReadOnlyMaterial>(
          key => CreateBw1FixedFunctionMaterial_(model,
                                                 key,
                                                 lazyBw1Textures,
                                                 gxFixedFunctionBlending));

      IHiddenMaterial? hiddenMaterial = null;
      foreach (var modlNode in bwModel.Nodes) {
        IReadOnlyMaterial[]? bw2FinMaterials =
            !modlNode.IsHidden && gameVersion == GameVersion.BW2
                ? modlNode
                  .Materials
                  .Select(modlMaterial => lazyBw2Materials[modlMaterial.Texture1])
                  .ToArray()
                : null;

        foreach (var modlMesh in modlNode.Meshes) {
          var (hasVertexColors, hasVertexAlpha) =
              GetVertexColorFlags_(gameVersion, modlNode, modlMesh);

          IReadOnlyMaterial finMaterial;
          if (modlNode.IsHidden) {
            finMaterial = hiddenMaterial ??=
                model.MaterialManager.AddHiddenMaterial();
          } else {
            var modlMaterial =
                modlNode.Materials[(int) modlMesh.MaterialIndex];
            finMaterial = gameVersion == GameVersion.BW1
                ? lazyBw1Materials[
                    Bw1MaterialKey.From((Bw1Material) modlMaterial,
                                        hasVertexColors,
                                        hasVertexAlpha)]
                : bw2FinMaterials![modlMesh.MaterialIndex];
          }

          foreach (var triangleStrip in modlMesh.TriangleStrips) {
            var vertices =
                new IVertex[triangleStrip.VertexAttributeIndicesList.Count];
            for (var i = 0; i < vertices.Length; i++) {
              var vertexAttributeIndices =
                  triangleStrip.VertexAttributeIndicesList[i];

              var position =
                  modlNode.Positions[vertexAttributeIndices.PositionIndex];
              var vertex = model.Skin.AddVertex(
                  flipSign * position.X * modlNode.Scale,
                  position.Y * modlNode.Scale,
                  position.Z * modlNode.Scale);
              vertices[i] = vertex;

              if (vertexAttributeIndices.NormalIndex != null) {
                var normal =
                    modlNode.Normals[
                        vertexAttributeIndices.NormalIndex.Value];
                vertex.SetLocalNormal(flipSign * normal.X,
                                      normal.Y,
                                      normal.Z);
              }

              if (hasVertexColors) {
                var color = vertexAttributeIndices.Color0Index != null
                    ? modlNode.Colors[vertexAttributeIndices.Color0Index.Value]
                    : FinColor.FromRgbaBytes(255, 255, 255, 255);
                vertex.SetColor(color);
              }

              if (vertexAttributeIndices.NodeIndex != null) {
                var finBone =
                    finBones[vertexAttributeIndices.NodeIndex.Value];
                vertex.SetBoneWeights(
                    model.Skin
                         .GetOrCreateBoneWeights(
                             VertexSpace.RELATIVE_TO_WORLD,
                             new BoneWeight(finBone, null, 1)));
              } else {
                var finBone = finBonesByModlNode[modlNode];
                vertex.SetBoneWeights(
                    model.Skin.GetOrCreateBoneWeights(
                        VertexSpace.RELATIVE_TO_BONE,
                        finBone));
              }

              var texCoordIndex0 = vertexAttributeIndices.TexCoordIndices[0];
              var texCoordIndex1 = vertexAttributeIndices.TexCoordIndices[1];
              if (texCoordIndex1 != null) {
                int texCoordIndex;
                if (texCoordIndex0 != null) {
                  texCoordIndex =
                      (texCoordIndex0.Value << 8) | texCoordIndex1.Value;
                } else {
                  texCoordIndex = texCoordIndex1.Value;
                }

                var uv = modlNode.UvMaps[0][texCoordIndex];
                vertex.SetUv(uv.U, uv.V);
              }
            }

            var triangleStripPrimitive = finMesh.AddTriangleStrip(vertices);
            if (finMaterial != null) {
              triangleStripPrimitive.SetMaterial(finMaterial);
            }
          }
        }
      }
    }

    return model;
  }

  private static void AddAnimFileToModel_(
      IModel model,
      IReadOnlyTreeFile animFile,
      GameVersion gameVersion,
      int flipSign,
      IDictionary<string, List<IBone>> finBonesByIdentifier,
      ConcurrentDictionary<IReadOnlyTreeFile, Lazy<IAnim>>? animCache) {
    IAnim ReadAnim(IReadOnlyTreeFile file)
      => gameVersion switch {
          GameVersion.BW1 => file.ReadNew<Bw1Anim>(Endianness.BigEndian),
          GameVersion.BW2 => file.ReadNew<Bw2Anim>(Endianness.BigEndian),
          _ => throw new ArgumentOutOfRangeException(nameof(gameVersion), gameVersion, null)
      };

    var anim = animCache != null
        ? animCache.GetOrAdd(animFile, f => new Lazy<IAnim>(() => ReadAnim(f))).Value
        : ReadAnim(animFile);

    var maxFrameCount = -1;
    foreach (var animBone in anim.AnimBones) {
      maxFrameCount = (int) Math.Max(maxFrameCount,
                                     Math.Max(
                                         animBone
                                             .PositionKeyframeCount,
                                         animBone
                                             .RotationKeyframeCount));
    }

    var finAnimation = model.AnimationManager.AddAnimation();
    finAnimation.Name = animFile.NameWithoutExtension.ToString();
    finAnimation.FrameRate = 30;
    finAnimation.FrameCount = maxFrameCount;

    // Each modl node binds to the FIRST matching anim bone by NodeId; duplicate
    // anim bone entries (e.g. FVDIEWATER.anim wid=41) must not overwrite earlier ones:
    //   main.dol file 0x1C635C..0x1C645C (RAM 0x801C935C..0x801C945C).
    // Apply exact identifier matches first, then fallbacks, so heuristic fallbacks
    // cannot shadow exact matches regardless of anim bone ordering.
    var animatedBones = new HashSet<IBone>();
    var fallbackBones = new List<(int animIndex, List<IBone> matchingBones)>();

    for (var b = 0; b < anim.AnimBones.Count; ++b) {
      var animNodeIdentifier = anim.AnimBones[b].GetIdentifier();
      if (finBonesByIdentifier.TryGetValue(
              animNodeIdentifier,
              out var exactBones)) {
        BindAnimBone_(finAnimation,
                      anim,
                      b,
                      flipSign,
                      exactBones,
                      animatedBones);
        continue;
      }

      if (TryGetFallbackBones_(
              animNodeIdentifier,
              finBonesByIdentifier,
              out var fallback)) {
        fallbackBones.Add((b, fallback));
      }
    }

    foreach (var (b, fallback) in fallbackBones) {
      BindAnimBone_(finAnimation,
                    anim,
                    b,
                    flipSign,
                    fallback,
                    animatedBones);
    }
  }

  private static bool TryGetFallbackBones_(
      string animNodeIdentifier,
      IDictionary<string, List<IBone>> finBonesByIdentifier,
      out List<IBone> matchingBones) {
    // TODO: Gross hack for the vet models, what's the real fix???
    if (animNodeIdentifier == Bw1Node.GetIdentifier(33) &&
        finBonesByIdentifier.TryGetValue(
            Bw1Node.GetIdentifier(34),
            out matchingBones!)) {
      return true;
    }

    if (finBonesByIdentifier.TryGetValue(
            animNodeIdentifier + 'X',
            out matchingBones!)) {
      return true;
    }

    if (finBonesByIdentifier.TryGetValue(
            "BONE_" + animNodeIdentifier,
            out matchingBones!)) {
      return true;
    }

    if (animNodeIdentifier == "WF_GRUNT_BACKPAC" &&
        finBonesByIdentifier.TryGetValue(
            "BONE_BCK_MISC",
            out matchingBones!)) {
      // TODO: Is this right?????
      return true;
    }

    matchingBones = null!;
    return false;
  }

  private static void BindAnimBone_(
      IModelAnimation finAnimation,
      IAnim anim,
      int animBoneIndex,
      int flipSign,
      List<IBone> matchingBones,
      HashSet<IBone> animatedBones) {
    if (matchingBones.All(animatedBones.Contains)) {
      return;
    }

    var animBone = anim.AnimBones[animBoneIndex];
    var animBoneFrames = anim.AnimBoneFrames[animBoneIndex];

    var positionFrames = animBoneFrames.PositionFrames
        .Select(axes => {
          var (fPX, fPY, fPZ) = axes;
          return new Vector3(flipSign * fPX, fPY, fPZ);
        })
        .ToArray();
    var rotationFrames = animBoneFrames.RotationFrames
        .Select(axes => {
          var (fRX, fRY, fRZ, frW) = axes;
          return new Quaternion(
              flipSign * fRX,
              fRY,
              fRZ,
              flipSign * frW);
        })
        .ToArray();

    foreach (var finBone in matchingBones) {
      if (!animatedBones.Add(finBone)) {
        continue;
      }

      var finBoneTracks = finAnimation.GetOrCreateBoneTracks(finBone);

      var fbtPositions =
          finBoneTracks.UseCombinedTranslationKeyframes(
              (int) animBone.PositionKeyframeCount);
      fbtPositions.SetAllKeyframes(positionFrames);

      var fbtRotations =
          finBoneTracks.UseCombinedQuaternionKeyframes(
              (int) animBone.RotationKeyframeCount);
      fbtRotations.SetAllKeyframes(rotationFrames);
    }
  }

  internal static (bool hasVertexColors, bool hasVertexAlpha)
      GetVertexColorFlags_(
          GameVersion gameVersion,
          IBwNode modlNode,
          BwMesh modlMesh) {
    if (modlNode.IsHidden ||
        gameVersion != GameVersion.BW1 ||
        modlNode.Colors.Count == 0) {
      return (false, false);
    }

    var hasVertexColors = false;
    foreach (var ts in modlMesh.TriangleStrips) {
      foreach (var v in ts.VertexAttributeIndicesList) {
        if (v.Color0Index is { } colorIndex) {
          hasVertexColors = true;
          // Only incorporate VERTEX_ALPHA_0 into the material equation if any
          // vertex actually uses non-opaque alpha; otherwise MASK foliage
          // loses its alpha-cutout classification and gets edge halos.
          if (modlNode.Colors[colorIndex].Ab < 255) {
            return (true, true);
          }
        }
      }
    }

    return (hasVertexColors, false);
  }

  internal readonly record struct Bw1TextureKey(
      string TextureName,
      WrapMode WrapModeU,
      WrapMode WrapModeV,
      UvType UvType);

  internal readonly record struct Bw1MaterialKey(
      string Texture1,
      string Texture2,
      uint MaterialColor,
      byte WrapMode0,
      byte WrapMode1,
      byte BlendMode0,
      ushort ShaderCategory,
      ushort CullMode,
      bool ReflectionEnable,
      ushort LightingFlags,
      bool HasVertexColors,
      bool HasVertexAlpha) {
    public static Bw1MaterialKey From(Bw1Material material,
                                      bool hasVertexColors,
                                      bool hasVertexAlpha) {
      byte wrapMode0 = 0;
      byte wrapMode1 = 0;
      byte blendMode0 = 4;
      ushort shaderCategory = 4;
      ushort cullMode = 1;
      var reflectionEnable = false;
      ushort lightingFlags = 0;

      var count = Math.Min((int) material.PropertyCount,
                           material.Properties.Length);
      for (var i = 0; i < count; ++i) {
        var prop = material.Properties[i];
        switch (prop.Key) {
          case Bw1MaterialPropertyKey.WRAP_MODE: {
            var slotValue = prop.AsSlotValue;
            if (slotValue.Slot == 0) {
              wrapMode0 = slotValue.Mode;
            } else if (slotValue.Slot == 1) {
              wrapMode1 = slotValue.Mode;
            }
            break;
          }
          case Bw1MaterialPropertyKey.BLEND_MODE: {
            var slotValue = prop.AsSlotValue;
            if (slotValue.Slot == 0) {
              blendMode0 = slotValue.Mode;
            }
            break;
          }
          case Bw1MaterialPropertyKey.SHADER_CATEGORY: {
            shaderCategory = prop.Value;
            break;
          }
          case Bw1MaterialPropertyKey.CULL_MODE: {
            cullMode = prop.Value;
            break;
          }
          case Bw1MaterialPropertyKey.REFLECTION_ENABLE: {
            reflectionEnable = prop.Value != 0;
            break;
          }
          case Bw1MaterialPropertyKey.LIGHTING_FLAGS: {
            lightingFlags = prop.Value;
            break;
          }
        }
      }

      return new Bw1MaterialKey(
          material.Texture1,
          material.Texture2,
          material.MaterialColor,
          wrapMode0,
          wrapMode1,
          blendMode0,
          shaderCategory,
          cullMode,
          reflectionEnable,
          lightingFlags,
          hasVertexColors,
          hasVertexAlpha);
    }
  }

  private static (WrapMode u, WrapMode v) DecodeWrapMode_(byte mode)
    => ((mode & 0x01) != 0 ? WrapMode.CLAMP : WrapMode.REPEAT,
        (mode & 0x04) != 0 ? WrapMode.CLAMP : WrapMode.REPEAT);

  internal static IReadOnlyMaterial CreateBw1FixedFunctionMaterial_(
      IModel model,
      Bw1MaterialKey key,
      ILazyDictionary<Bw1TextureKey, IReadOnlyTexture> lazyTextures,
      GxFixedFunctionBlending gxFixedFunctionBlending) {
    var finMaterial = model.MaterialManager.AddFixedFunctionMaterial();

    var useReflection = (key.ReflectionEnable || key.ShaderCategory == 3) &&
                        !string.IsNullOrEmpty(key.Texture2);
    finMaterial.Name = !string.IsNullOrEmpty(key.Texture1)
        ? useReflection ? $"{key.Texture1}_{key.Texture2}" : key.Texture1
        : "material";

    finMaterial.CullingMode = key.CullMode switch {
        0 => CullingMode.SHOW_BOTH,
        2 => CullingMode.SHOW_BACK_ONLY,
        _ => CullingMode.SHOW_FRONT_ONLY,
    };

    var ignoreLights = key.LightingFlags == 1;
    finMaterial.IgnoreLights = ignoreLights;

    var equations = finMaterial.Equations;
    var colorOps = equations.ColorOps;
    var scalarOps = equations.ScalarOps;

    IColorValue rasColor = colorOps.One;
    IScalarValue matAlpha = scalarOps.One;
    if (key.MaterialColor != 0xFFFFFFFFu) {
      var r = (byte) (key.MaterialColor & 0xFF) / 255f;
      var g = (byte) ((key.MaterialColor >> 8) & 0xFF) / 255f;
      var b = (byte) ((key.MaterialColor >> 16) & 0xFF) / 255f;
      var a = (byte) ((key.MaterialColor >> 24) & 0xFF) / 255f;
      rasColor = equations.CreateColorConstant(r, g, b);
      matAlpha = equations.CreateScalarConstant(a);
    }

    var rasAlpha = matAlpha;
    if (key.HasVertexColors) {
      var vertexColor0 = equations.CreateOrGetColorInput(
          FixedFunctionSource.VERTEX_COLOR_0);
      rasColor = colorOps.Multiply(rasColor, vertexColor0);
    }
    if (key.HasVertexAlpha) {
      var vertexAlpha0 = equations.CreateOrGetScalarInput(
          FixedFunctionSource.VERTEX_ALPHA_0);
      rasAlpha = scalarOps.Multiply(rasAlpha, vertexAlpha0);
    }

    IReadOnlyTexture? finTex1 = null;
    IColorValue tex1Color = colorOps.Zero;
    IScalarValue tex1Alpha = scalarOps.Zero;
    if (!string.IsNullOrEmpty(key.Texture1)) {
      var (wrapU0, wrapV0) = DecodeWrapMode_(key.WrapMode0);
      finTex1 = lazyTextures[
          new Bw1TextureKey(key.Texture1, wrapU0, wrapV0, UvType.STANDARD)];
      (tex1Color, tex1Alpha) = finMaterial.AddTextureSourceColorAlpha(finTex1);
    }

    IColorValue surfaceColor;
    IScalarValue surfaceAlpha;
    if (useReflection) {
      var (wrapU1, wrapV1) = DecodeWrapMode_(key.WrapMode1);
      var finTex2 = lazyTextures[
          new Bw1TextureKey(key.Texture2, wrapU1, wrapV1, UvType.SPHERICAL)];
      var tex2Color = finMaterial.AddTextureSourceColor(finTex2);

      surfaceColor = colorOps.Multiply(
          colorOps.MixWithScalar(tex1Color, tex2Color, rasAlpha),
          rasColor);
      surfaceAlpha = finTex1 is { TransparencyType: TransparencyType.OPAQUE } &&
                     matAlpha.IsOne()
          ? scalarOps.One
          : scalarOps.Multiply(tex1Alpha, matAlpha);
    } else {
      surfaceColor = colorOps.Multiply(tex1Color, rasColor);
      surfaceAlpha = finTex1 is { TransparencyType: TransparencyType.OPAQUE } &&
                     rasAlpha.IsOne()
          ? scalarOps.One
          : scalarOps.Multiply(tex1Alpha, rasAlpha);
    }

    var (finalColor, finalAlpha) = ignoreLights
        ? (surfaceColor, surfaceAlpha)
        : equations.GenerateLighting((surfaceColor, surfaceAlpha),
                                     colorOps.One);
    equations.SetOutputColorAlpha((finalColor, finalAlpha));

    var isMaskMaterial = finTex1 is { TransparencyType: TransparencyType.MASK } &&
                         (useReflection ? matAlpha.IsOne() : rasAlpha.IsOne());

    switch (key.BlendMode0) {
      case 2: {
        gxFixedFunctionBlending.ApplyBlending(
            finMaterial,
            GxBlendMode.BLEND,
            GxBlendFactor.SRC_ALPHA,
            GxBlendFactor.ONE,
            GxLogicOp.CLEAR);
        finMaterial.DepthMode = DepthMode.READ_ONLY;
        break;
      }
      case 3: {
        gxFixedFunctionBlending.ApplyBlending(
            finMaterial,
            GxBlendMode.SUBTRACT,
            GxBlendFactor.SRC_ALPHA,
            GxBlendFactor.ONE,
            GxLogicOp.CLEAR);
        finMaterial.DepthMode = DepthMode.READ_ONLY;
        break;
      }
      case 5: {
        gxFixedFunctionBlending.ApplyBlending(
            finMaterial,
            GxBlendMode.BLEND,
            GxBlendFactor.ONE_MINUS_SRC_ALPHA,
            GxBlendFactor.SRC_ALPHA,
            GxLogicOp.CLEAR);
        finMaterial.DepthMode = DepthMode.READ_AND_WRITE;
        break;
      }
      case 6: {
        gxFixedFunctionBlending.ApplyBlending(
            finMaterial,
            GxBlendMode.BLEND,
            GxBlendFactor.ONE,
            GxBlendFactor.SRC_ALPHA,
            GxLogicOp.CLEAR);
        finMaterial.DepthMode = DepthMode.READ_AND_WRITE;
        break;
      }
      case 7: {
        finMaterial.SetBlending(BlendEquation.ADD,
                                BlendFactor.ZERO,
                                BlendFactor.ONE,
                                LogicOp.COPY);
        finMaterial.DepthMode = DepthMode.READ_AND_WRITE;
        break;
      }
      default: {
        if (finalAlpha.IsOne() || isMaskMaterial) {
          gxFixedFunctionBlending.ApplyBlending(
              finMaterial,
              GxBlendMode.NONE,
              GxBlendFactor.ONE,
              GxBlendFactor.ZERO,
              GxLogicOp.CLEAR);
        } else {
          gxFixedFunctionBlending.ApplyBlending(
              finMaterial,
              GxBlendMode.BLEND,
              GxBlendFactor.SRC_ALPHA,
              GxBlendFactor.ONE_MINUS_SRC_ALPHA,
              GxLogicOp.CLEAR);
        }
        finMaterial.DepthMode = DepthMode.READ_AND_WRITE;
        break;
      }
    }

    if (!finalAlpha.IsOne()) {
      finMaterial.SetDefaultAlphaCompare(
          isMaskMaterial
              ? TransparencyType.MASK
              : TransparencyType.TRANSPARENT);
    } else {
      finMaterial.DisableAlphaCompare();
    }

    return finMaterial;
  }
}