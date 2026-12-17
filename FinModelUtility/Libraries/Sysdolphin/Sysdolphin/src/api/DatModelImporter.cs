using System.Numerics;

using CommunityToolkit.HighPerformance;

using fin.data.lazy;
using fin.image;
using fin.image.formats;
using fin.io;
using fin.language.equations.fixedFunction;
using fin.language.equations.fixedFunction.impl;
using fin.math.matrix.four;
using fin.math.rotations;
using fin.math.transform;
using fin.model;
using fin.model.impl;
using fin.model.io.importers;
using fin.model.util;
using fin.util.enums;
using fin.util.hex;

using gx;
using gx.displayList;

using schema.binary;

using SixLabors.ImageSharp.PixelFormats;

using sysdolphin.schema;
using sysdolphin.schema.material;
using sysdolphin.schema.melee;
using sysdolphin.schema.mesh;
using sysdolphin.schema.texture;

namespace sysdolphin.api;

public sealed class DatModelImporter
    : IModelImporter<DatModelImporter, DatModelFileBundle> {
  public IModel Import(DatModelFileBundle modelFileBundle)
    => this.Import(modelFileBundle, out _, out _, out _, out _, out _);

  public IModel Import(
      DatModelFileBundle modelFileBundle,
      out HashSet<IReadOnlyStandaloneFile> files,
      out DatSubfile datSubfile,
      out IReadOnlyDictionary<JObj, IReadOnlyBone> outFinBoneByJObj,
      out IReadOnlyList<(JObj jObj,
          byte jObjIndex,
          DObj dObj,
          byte dObjIndex)> sortedJObjsAndDObjs,
      out IReadOnlyDictionary<DObj, IMesh> outFinMeshByDObj)
    => this.Import(modelFileBundle,
                   null,
                   null,
                   out files,
                   out datSubfile,
                   out outFinBoneByJObj,
                   out sortedJObjsAndDObjs,
                   out outFinMeshByDObj);

  public unsafe IModel Import(
      DatModelFileBundle modelFileBundle,
      IReadOnlySet<byte>? excludedDObjIndices,
      IReadOnlySet<byte>? hiddenDObjIndices,
      out HashSet<IReadOnlyStandaloneFile> files,
      out DatSubfile datSubfile,
      out IReadOnlyDictionary<JObj, IReadOnlyBone> outFinBoneByJObj,
      out IReadOnlyList<(JObj jObj,
          byte jObjIndex,
          DObj dObj,
          byte dObjIndex)> sortedJObjsAndDObjs,
      out IReadOnlyDictionary<DObj, IMesh> outFinMeshByDObj,
      int? secondaryRootParentBoneIndex = null,
      (string Name, IColorConstant DefaultValue)? diffuseColorRegister = null) {
    var dat = modelFileBundle.DatFile.ReadNew<Dat>(Endianness.BigEndian);
    datSubfile = dat.Subfiles.Single();

    files = modelFileBundle.Files.ToHashSet();
    var finModel = new ModelImpl {
        FileBundle = modelFileBundle,
        Files = files
    };
    var finSkin = finModel.Skin;

    // Adds skeleton
    var jObjByOffset = datSubfile.JObjByOffset;
    var finBoneByJObj = new Dictionary<JObj, IReadOnlyBone>();
    outFinBoneByJObj = finBoneByJObj;
    var boneWeightsByJObj = new Dictionary<JObj, IBoneWeights>();
    var inverseBindMatrixByJObj =
        new Dictionary<JObj, IReadOnlyFinMatrix4x4>();
    var rootJObjs = datSubfile.RootJObjs.ToArray();
    var secondaryRootJObjs = new HashSet<JObj>();
    var boneQueue = new Queue<(IBone finParentBone, JObj datBone)>();

    Span<Matrix4x4> inverseBindMatrixBuffer = stackalloc Matrix4x4[1];
    Span<float> inverseBindMatrixFloatBuffer
        = inverseBindMatrixBuffer.Cast<Matrix4x4, float>();

    var attachSecondaryRoots =
        secondaryRootParentBoneIndex != null && rootJObjs.Length > 1;
    if (attachSecondaryRoots) {
      boneQueue.Enqueue((finModel.Skeleton.Root, rootJObjs[0]));
    } else {
      foreach (var datRootBone in rootJObjs) {
        boneQueue.Enqueue((finModel.Skeleton.Root, datRootBone));
      }
    }

    var secondaryRootsEnqueued = !attachSecondaryRoots;
    while (boneQueue.Count > 0 || !secondaryRootsEnqueued) {
      if (boneQueue.Count == 0) {
        secondaryRootsEnqueued = true;
        var parentBoneIndex = secondaryRootParentBoneIndex!.Value;
        var jObjs = datSubfile.JObjs.ToArray();
        var parentBone = parentBoneIndex >= 0 &&
                         parentBoneIndex < jObjs.Length &&
                         finBoneByJObj.TryGetValue(jObjs[parentBoneIndex],
                                                   out var foundBone)
            ? (IBone) foundBone
            : finModel.Skeleton.Root;
        foreach (var secondaryRoot in rootJObjs.Skip(1)) {
          if (parentBone != finModel.Skeleton.Root) {
            secondaryRootJObjs.Add(secondaryRoot);
          }
          boneQueue.Enqueue((parentBone, secondaryRoot));
        }
        continue;
      }

      var (finParentBone, jObj) = boneQueue.Dequeue();

      var position = secondaryRootJObjs.Contains(jObj)
          ? Vector3.Zero
          : jObj.Position;
      var finBone = finParentBone.AddChild(position);
      // Set Euler angles directly to avoid quaternion roundtrip collapsing
      // (+/-pi, +/-pi, +/-pi) into (0, 0, 0) for partial FigaTree tracks.
      finBone.Transform.LocalEulerRadians = jObj.RotationRadians;
      finBone.Transform.SetScale(jObj.Scale);
      finBone.Name = jObj.Name;

      finBoneByJObj[jObj] = finBone;
      boneWeightsByJObj[jObj] =
          finSkin.GetOrCreateBoneWeights(VertexSpace.RELATIVE_TO_BONE,
                                         finBone);

      var inverseBindMatrixValues = jObj.InverseBindMatrixValues;
      if (inverseBindMatrixValues != null) {
        inverseBindMatrixValues.CopyTo(inverseBindMatrixFloatBuffer);
        inverseBindMatrixFloatBuffer[15] = 1;
      } else {
        inverseBindMatrixBuffer[0] = Matrix4x4.Identity;
      }

      inverseBindMatrixByJObj[jObj]
          = new FinMatrix4x4(inverseBindMatrixFloatBuffer).TransposeInPlace();

      foreach (var datChildBone in jObj.GetChildren()) {
        boneQueue.Enqueue((finBone, datChildBone));
      }
    }

    // Adds animations
    {
      var sObjAnimations
          = datSubfile
            .GetRootNodesOfType<SObj>()
            .SelectMany(sObj => sObj.JObjDescs?.Values ?? [])
            .SelectMany(jObjDesc => jObjDesc.JointAnimations?.Values.Select(
                                        a => (jObjDesc.RootJObj, a)) ??
                                    []);
      var gObjAnimations
          = datSubfile
            .GetRootNodesOfType<GrMapHead>()
            .SelectMany(mapHead => mapHead.ModelGroups ?? [])
            .SelectMany(gObj => gObj.JointAnimations?.Values.Select(
                                    a => (gObj.RootJObj, a)) ??
                                []);
      var rootJointAnims
          = sObjAnimations.Concat(gObjAnimations);

      var i = 0;
      foreach (var (rootJObj, rootJointAnim) in rootJointAnims) {
        var finAnimation = finModel.AnimationManager.AddAnimation();
        finAnimation.Name = $"animation {i++}";
        finAnimation.FrameRate = 30;

        foreach (var (jObj, jointAnim)
                 in rootJObj
                    .GetSelfAndChildrenAndSiblings()
                    .Zip(rootJointAnim.GetSelfAndChildrenAndSiblings())) {
          var aObj = jointAnim.AObj;
          if (aObj == null) {
            continue;
          }

          finAnimation.FrameCount
              = Math.Max(finAnimation.FrameCount, (int) aObj.EndFrame);

          var finBone = finBoneByJObj[jObj];
          var boneTracks = finAnimation.GetOrCreateBoneTracks(finBone);

          DatBoneTracksHelper.AddDatKeyframesToBoneTracks(
              aObj.FObjs,
              boneTracks);
        }
      }
    }

    // Adds mesh and materials
    var mObjByOffset = new Dictionary<uint, MObj>();
    var tObjByOffset = new Dictionary<uint, TObj>();
    foreach (var jObj in datSubfile.JObjs) {
      foreach (var dObj in jObj.DObjs) {
        var mObj = dObj.MObj;
        if (mObj != null) {
          mObjByOffset[dObj.MObjOffset] = mObj;
          foreach (var (tObjOffset, tObj) in mObj.TObjsAndOffsets) {
            tObjByOffset[tObjOffset] = tObj;
          }
        }
      }
    }

    var finMaterialManager = finModel.MaterialManager;
    var finTexturesByTObjOffset =
        new LazyDictionary<uint, ITexture>(tObjOffset => {
          var tObj = tObjByOffset[tObjOffset];

          IImage image = tObj.Image;
          if (tObj.WrapT == GxWrapMode.GX_MIRROR) {
            var width = image.Width;
            var height = image.Height;

            var flippedImage =
                new Rgba32Image(image.PixelFormat, width, height);
            image.Access(getHandler => {
              using var flippedImageLock = flippedImage.Lock();
              var flippedImageScan0 = flippedImageLock.Pixels;
              for (var y = 0; y < height; ++y) {
                for (var x = 0; x < width; ++x) {
                  getHandler(x,
                             height - 1 - y,
                             out var r,
                             out var g,
                             out var b,
                             out var a);

                  flippedImageScan0[y * width + x] = new Rgba32(r, g, b, a);
                }
              }
            });

            image = flippedImage;
          }

          var finTexture = finMaterialManager.CreateTexture(image);
          finTexture.Name = tObj.Name ?? tObjOffset.ToHex();

          finTexture.MagFilter = tObj.MagFilter.ToFinMagFilter();

          var lod = tObj.Lod;
          if (lod != null) {
            finTexture.MinFilter = lod.MinFilter.ToFinMinFilter();
            finTexture.LodBias = lod.Bias;
          } else {
            finTexture.MinFilter = TextureMinFilter.LINEAR;
          }

          finTexture.WrapModeU = tObj.WrapS.ToFinWrapMode();
          finTexture.WrapModeV = tObj.WrapT.ToFinWrapMode();

          finTexture.UvIndex = tObj.TexGenSrc switch {
              >= GxTexGenSrc.Tex0 and <= GxTexGenSrc.Tex7
                  => tObj.TexGenSrc - GxTexGenSrc.Tex0,
              _ => 0,
          };
          finTexture.UvType = tObj.Flags.GetCoord() switch {
              Coord.UV         => UvType.STANDARD,
              Coord.REFLECTION => UvType.SPHERICAL,
              _                => UvType.STANDARD
          };

          FinMatrix4x4Util.FromTrs(tObj.Translation,
                                   tObj.RotationRadians.CreateZyxRadians(),
                                   tObj.Scale)
                          .InvertInPlace()
                          .Decompose(out var tObjTranslation,
                                     out var tObjRotation,
                                     out var tObjScale);
          finTexture.TextureTransform
                    .SetTranslation3d(tObjTranslation)
                    .SetRotationRadians3d(tObjRotation.ToEulerRadians())
                    .SetScale3d(tObjScale *
                                new Vector3(
                                    tObj.RepeatS,
                                    tObj.RepeatT,
                                    1));

          return finTexture;
        });
    var finMaterialsAndTextureMatricesByMObjOffset =
        new LazyDictionary<(uint, CullingMode), IMaterial?>(
            (mObjOffsetAndCullingMode => {
              var (mObjOffset, cullingMode) = mObjOffsetAndCullingMode;
              if (mObjOffset == 0) {
                return null;
              }

              var mObj = mObjByOffset[mObjOffset];
              var tObjsAndOffsets = mObj.TObjsAndOffsets.ToArray();

              var tObjsAndFinTextures =
                  new (TObj, ITexture)[tObjsAndOffsets.Length];
              for (var i = 0; i < tObjsAndOffsets.Length; i++) {
                var (tObjOffset, tObj) = tObjsAndOffsets[i];
                tObjsAndFinTextures[i] = (
                    tObj, finTexturesByTObjOffset[tObjOffset]);
              }

              var fixedFunctionMaterial =
                  finMaterialManager.AddFixedFunctionMaterial();
              fixedFunctionMaterial.Name = mObj.Name ?? mObjOffset.ToHex();
              fixedFunctionMaterial.CullingMode = cullingMode;

              var mObjMaterial = mObj.Material;
              fixedFunctionMaterial.Shininess = mObjMaterial.Shininess;
              // TODO: This results in some issues with sorting
              if (mObj.RenderMode.CheckFlag(RenderMode.NO_ZUPDATE)) {
                fixedFunctionMaterial.DepthMode = DepthMode.READ_ONLY;
              }

              this.PopulateFixedFunctionMaterial_(mObj,
                                                  tObjsAndFinTextures,
                                                  fixedFunctionMaterial,
                                                  diffuseColorRegister);

              var peDesc = mObj.PeDesc;
              if (peDesc == null) {
                fixedFunctionMaterial.SetAlphaCompare(
                    AlphaCompareType.Greater,
                    0);
              } else {
                fixedFunctionMaterial.DepthCompareType =
                    peDesc.DepthFunction.ToFinDepthCompareType();

                new GxFixedFunctionBlending().ApplyBlending(
                    fixedFunctionMaterial,
                    peDesc.BlendMode,
                    peDesc.SrcFactor,
                    peDesc.DstFactor,
                    peDesc.BlendOp);
                fixedFunctionMaterial.SetAlphaCompare(
                    peDesc.AlphaOp.ToFinAlphaOp(),
                    peDesc.AlphaComp0.ToFinAlphaCompareType(),
                    peDesc.AlphaRef0,
                    peDesc.AlphaComp1.ToFinAlphaCompareType(),
                    peDesc.AlphaRef1);
              }

              return fixedFunctionMaterial;
            }));

    // Collects JObj -> DObj tree while preserving the original DObj indices
    // expected by SSBM visibility tables, then builds the IMesh/SubMesh tree.
    LinkedList<(JObj jObj, byte jObjIndex, DObj dObj, byte dObjIndex)>
        allJObjsAndDObjs = [];
    var includedDObjsByJObj =
        new Dictionary<JObj, List<(DObj dObj, byte dObjIndex)>>();
    var jObjOrderByJObj = new Dictionary<JObj, int>();
    var topLevelJObjs = datSubfile.RootJObjs
                                  .SelectMany(r => r.GetSelfAndSiblings())
                                  .ToArray();
    {
      byte rootIndex = 0;
      var globalJObjOrder = 0;
      foreach (var topLevelJObj in topLevelJObjs) {
        byte dObjIndex = 0;
        CollectJObjSubtree_(topLevelJObj,
                            rootIndex,
                            ref globalJObjOrder,
                            ref dObjIndex);
        rootIndex++;
      }

      void CollectJObjSubtree_(
          JObj jObj,
          byte currentRootIndex,
          ref int jObjOrder,
          ref byte currentDObjIndex) {
        jObjOrderByJObj[jObj] = jObjOrder++;

        List<(DObj dObj, byte dObjIndex)>? includedDObjs = null;
        foreach (var dObj in jObj.DObjs) {
          var thisDObjIndex = currentDObjIndex++;
          // TODO: Support LODs instead of skipping lower-LOD DObjs.
          if (excludedDObjIndices?.Contains(thisDObjIndex) ?? false) {
            continue;
          }

          includedDObjs ??= [];
          includedDObjs.Add((dObj, thisDObjIndex));
          allJObjsAndDObjs.AddLast(
              (jObj, currentRootIndex, dObj, thisDObjIndex));
        }

        if (includedDObjs != null) {
          includedDObjsByJObj[jObj] = includedDObjs;
        }

        foreach (var childJObj in jObj.GetChildren()) {
          CollectJObjSubtree_(childJObj,
                              currentRootIndex,
                              ref jObjOrder,
                              ref currentDObjIndex);
        }
      }
    }

    var jObjsWithGeometry = new HashSet<JObj>();
    bool MarkSubtreeGeometry_(JObj jObj) {
      var hasGeometry = includedDObjsByJObj.ContainsKey(jObj);
      foreach (var childJObj in jObj.GetChildren()) {
        if (MarkSubtreeGeometry_(childJObj)) {
          hasGeometry = true;
        }
      }

      if (hasGeometry) {
        jObjsWithGeometry.Add(jObj);
      }

      return hasGeometry;
    }

    foreach (var topLevelJObj in topLevelJObjs) {
      MarkSubtreeGeometry_(topLevelJObj);
    }

    var finMeshByDObj = new Dictionary<DObj, IMesh>();
    outFinMeshByDObj = finMeshByDObj;

    void BuildMeshHierarchy_(JObj jObj, IMesh? parentMesh) {
      if (!jObjsWithGeometry.Contains(jObj)) {
        return;
      }

      var jObjMesh = parentMesh?.AddSubMesh() ?? finSkin.AddMesh();
      jObjMesh.Name = jObj.Name ?? $"JObj {jObjOrderByJObj[jObj]}";
      if (jObj.Flags.CheckFlag(JObjFlags.HIDDEN)) {
        jObjMesh.DefaultDisplayState = MeshDisplayState.HIDDEN;
      }

      if (includedDObjsByJObj.TryGetValue(jObj, out var dObjs)) {
        foreach (var (dObj, dObjIndex) in dObjs) {
          var dObjMesh = jObjMesh.AddSubMesh();
          dObjMesh.Name = dObj.Name ?? $"DObj {dObjIndex}";
          if (hiddenDObjIndices?.Contains(dObjIndex) ?? false) {
            dObjMesh.DefaultDisplayState = MeshDisplayState.HIDDEN;
          }

          finMeshByDObj[dObj] = dObjMesh;
        }
      }

      foreach (var childJObj in jObj.GetChildren()) {
        BuildMeshHierarchy_(childJObj, jObjMesh);
      }
    }

    foreach (var topLevelJObj in topLevelJObjs) {
      BuildMeshHierarchy_(topLevelJObj, null);
    }

    // Sorts all dObjs so that the opaque ones are rendered first, and then the translucent (XLU) ones
    sortedJObjsAndDObjs
        = allJObjsAndDObjs
          .OrderBy(
              tuple => tuple.dObj.MObj?.RenderMode.CheckFlag(RenderMode.XLU) ??
                       false)
          .ToArray();

    foreach (var (jObj, _, dObj, _) in sortedJObjsAndDObjs) {
      var defaultBoneWeights = boneWeightsByJObj[jObj];
      var mObjOffset = dObj.MObjOffset;

      var finMesh = finMeshByDObj[dObj];
      var isXlu = dObj.MObj?.RenderMode.CheckFlag(RenderMode.XLU) ?? false;
      var inversePriority = isXlu ? 1u : 0u;

      // Adds polygons
      foreach (var pObj in dObj.PObjs) {
        var pObjFlags = pObj.Header.Flags;
        var cullingMode = (pObjFlags.CheckFlag(PObjFlags.CULLFRONT),
                           pObjFlags.CheckFlag(PObjFlags.CULLBACK))
            switch {
                (true, true)  => CullingMode.SHOW_BOTH,
                (true, false) => CullingMode.SHOW_FRONT_ONLY,
                (false, true) => CullingMode.SHOW_BACK_ONLY,
                _             => CullingMode.SHOW_BOTH
            };

        var finMaterial =
            finMaterialsAndTextureMatricesByMObjOffset[
                (mObjOffset, cullingMode)];

        var vertexSpace = pObj.VertexSpace;
        // Single-bone envelope slots in Sysdolphin store vertices in bone-local
        // space without an inverse bind matrix; only multi-bone blends use IBM.
        var finWeights =
            pObj.Weights
                ?.Select(pObjWeights => {
                  if (pObjWeights.Count == 1) {
                    var singleJObj = jObjByOffset[pObjWeights[0].JObjOffset];
                    return boneWeightsByJObj[singleJObj];
                  }

                  return finSkin.GetOrCreateBoneWeights(
                      vertexSpace,
                      pObjWeights
                          .Select(pObjWeight => {
                            var weightJObj =
                                jObjByOffset[pObjWeight.JObjOffset];
                            return new BoneWeight(
                                finBoneByJObj[weightJObj],
                                inverseBindMatrixByJObj[weightJObj],
                                pObjWeight.Weight);
                          })
                          .ToArray());
                })
                .ToArray();

        foreach (var datPrimitive in pObj.Primitives) {
          var finVertices =
              datPrimitive
                  .Vertices
                  .Select(datVertex => {
                    var finVertex = finSkin.AddVertex(datVertex.Position);
                    if (datVertex.Normal is { } normal) {
                      finVertex.SetLocalNormal(normal);
                    }
                    // TODO: Add support for binormal/tangents for bump-mapping

                    finVertex.SetColor(datVertex.Color);

                    for (var u = 0; u < datVertex.Uvs.Length; ++u) {
                      if (datVertex.Uvs[u] is { } uv) {
                        finVertex.SetUv(u, uv.X, uv.Y);
                      }
                    }

                    // TODO: Is this right???
                    if (datVertex.WeightId != null) {
                      if (finWeights != null) {
                        finVertex.SetBoneWeights(
                            finWeights[datVertex.WeightId.Value]);
                      }
                    } else {
                      finVertex.SetBoneWeights(defaultBoneWeights);
                    }

                    return finVertex;
                  })
                  .ToArray();

          var finPrimitive = datPrimitive.Type switch {
              GxPrimitiveType.GX_TRIANGLES =>
                  finMesh.AddTriangles(finVertices),
              GxPrimitiveType.GX_QUADS => finMesh.AddQuads(finVertices),
              GxPrimitiveType.GX_TRIANGLE_STRIP => finMesh.AddTriangleStrip(
                  finVertices),
              GxPrimitiveType.GX_POINTS => finMesh.AddPoints(finVertices),
              _ => throw new ArgumentOutOfRangeException()
          };

          finPrimitive.SetInversePriority(inversePriority);
          if (finMaterial != null) {
            finPrimitive.SetMaterial(finMaterial);
          }
        }
      }
    }

    return finModel;
  }

  /// <summary>
  ///   Shamelessly stolen from:
  ///   https://github.com/Ploaj/HSDLib/blob/93a906444f34951c6eed4d8c6172bba43d4ada98/HSDRawViewer/Shader/gx_lightmap.frag
  /// </summary>
  private void PopulateFixedFunctionMaterial_(
      MObj mObj,
      IReadOnlyList<(TObj, ITexture)> tObjsAndFinTextures,
      IFixedFunctionMaterial fixedFunctionMaterial,
      (string Name, IColorConstant DefaultValue)? diffuseColorRegister) {
    var equations = fixedFunctionMaterial.Equations;

    var colorOps = equations.ColorOps;
    var scalarOps = equations.ScalarOps;

    for (var i = 0; i < tObjsAndFinTextures.Count; ++i) {
      var (_, finTexture) = tObjsAndFinTextures[i];
      fixedFunctionMaterial.SetTextureSource(i, finTexture);
    }

    var renderMode = mObj.RenderMode;
    var material = mObj.Material;

    var hasConstantRenderMode = renderMode.CheckFlag(RenderMode.CONSTANT);
    var hasDiffuseRenderMode = renderMode.CheckFlag(RenderMode.DIFFUSE);
    var hasSpecularRenderMode = renderMode.CheckFlag(RenderMode.SPECULAR);

    // Diffuse
    var diffuseRgba = hasConstantRenderMode || hasDiffuseRenderMode
        ? material.DiffuseColor
        : fin.schema.color.Rgba32.WHITE;
    IColorValue diffuseSurfaceInput = equations.CreateColorConstant(
        diffuseRgba.Rf, diffuseRgba.Gf, diffuseRgba.Bf);
    if (diffuseColorRegister is { } colorRegisterSpec) {
      var colorRegister = fixedFunctionMaterial.Registers.GetOrCreateColorRegister(
          colorRegisterSpec.Name,
          colorRegisterSpec.DefaultValue);
      var isWhiteRgb = diffuseRgba.Rb == 255 &&
                       diffuseRgba.Gb == 255 &&
                       diffuseRgba.Bb == 255;
      diffuseSurfaceInput = isWhiteRgb
          ? colorRegister
          : colorOps.Multiply(diffuseSurfaceInput, colorRegister);
    }

    var hasVertexColorAlpha = renderMode.CheckFlag(RenderMode.VERTEX);
    var (diffuseSurfaceColor, diffuseSurfaceAlpha)
        = fixedFunctionMaterial.GenerateDiffuse(
            (diffuseSurfaceInput,
             equations.CreateScalarConstant(
                 material.DiffuseColor.Af * material!.Alpha)),
            null,
            (hasVertexColorAlpha, hasVertexColorAlpha));

    // Ambient
    IColorValue? ambientSurfaceColor = equations.CreateColorConstant(
        material.AmbientColor.Rf,
        material.AmbientColor.Gf,
        material.AmbientColor.Bf);

    IScalarValue? ambientSurfaceAlpha = equations.CreateScalarConstant(
        material.AmbientColor.Af);

    // Specular
    IColorValue? specularSurfaceColor = equations.CreateColorConstant(
        material.SpecularColor.Rf,
        material.SpecularColor.Gf,
        material.SpecularColor.Bf);

    IScalarValue? specularSurfaceAlpha = equations.CreateScalarConstant(
        material.SpecularColor.Af);

    // Lighting passes
    IColorValue ambientLightColor = ColorConstant.ZERO;
    IColorValue diffuseLightColor = ColorConstant.ONE;
    IColorValue specularLightColor = ColorConstant.ZERO;

    var lightingPasses = new LinkedList<TObjFlags>();
    lightingPasses.AddLast(TObjFlags.LIGHTMAP_DIFFUSE);

    // Shamelessly stolen from:
    // https://github.com/Ploaj/HSDLib/blob/93a906444f34951c6eed4d8c6172bba43d4ada98/HSDRawViewer/Shader/gx_material.frag#L81
    if (!(hasConstantRenderMode && !hasDiffuseRenderMode)) {
      lightingPasses.AddFirst(TObjFlags.LIGHTMAP_AMBIENT);
      ambientLightColor = equations.CreateOrGetColorInput(
          FixedFunctionSource.LIGHT_AMBIENT_COLOR);

      if (hasDiffuseRenderMode) {
        diffuseLightColor = equations.GetMergedLightDiffuseColor();
      }

      if (hasSpecularRenderMode) {
        lightingPasses.AddLast(TObjFlags.LIGHTMAP_SPECULAR);
        specularLightColor = equations.GetMergedLightSpecularColor();
      }
    }

    foreach (var lightingPass in lightingPasses) {
      IColorValue? color;
      IScalarValue? alpha;

      switch (lightingPass) {
        case TObjFlags.LIGHTMAP_DIFFUSE: {
          color = diffuseSurfaceColor;
          alpha = diffuseSurfaceAlpha;
          break;
        }
        case TObjFlags.LIGHTMAP_AMBIENT: {
          color = ambientSurfaceColor;
          alpha = ambientSurfaceAlpha;
          break;
        }
        case TObjFlags.LIGHTMAP_SPECULAR: {
          color = specularSurfaceColor;
          alpha = specularSurfaceAlpha;
          break;
        }
        default: throw new NotImplementedException();
      }

      for (var i = 0; i < tObjsAndFinTextures.Count; ++i) {
        var (tObj, _) = tObjsAndFinTextures[i];
        if (!tObj.Flags.CheckFlag(lightingPass)) {
          continue;
        }

        this.PerformTextureLightingPass_(
            tObj,
            i,
            equations,
            colorOps,
            scalarOps,
            ref color,
            ref alpha);

        switch (lightingPass) {
          case TObjFlags.LIGHTMAP_DIFFUSE: {
            diffuseSurfaceColor = color;
            diffuseSurfaceAlpha = alpha;
            break;
          }
          case TObjFlags.LIGHTMAP_AMBIENT: {
            ambientSurfaceColor = color;
            ambientSurfaceAlpha = alpha;
            break;
          }
          case TObjFlags.LIGHTMAP_SPECULAR: {
            specularSurfaceColor = color;
            specularSurfaceAlpha = alpha;
            break;
          }
        }
      }
    }

    var ambientAndDiffuseLightingColor = colorOps.Add(
        colorOps.Multiply(ambientSurfaceColor, ambientLightColor),
        diffuseLightColor);

    var ambientAndDiffuseComponent = colorOps.Multiply(
        ambientAndDiffuseLightingColor,
        diffuseSurfaceColor);

    var specularComponent =
        colorOps.Multiply(specularSurfaceColor, specularLightColor);

    // Performs ext lighting pass
    var extLightingColor = colorOps.Add(
        ambientAndDiffuseComponent,
        specularComponent);
    var extLightingAlpha = diffuseSurfaceAlpha;

    for (var i = 0; i < tObjsAndFinTextures.Count; ++i) {
      var (tObj, _) = tObjsAndFinTextures[i];
      if (!tObj.Flags.CheckFlag(TObjFlags.LIGHTMAP_EXT)) {
        continue;
      }

      this.PerformTextureLightingPass_(
          tObj,
          i,
          equations,
          colorOps,
          scalarOps,
          ref extLightingColor,
          ref extLightingAlpha);
    }

    // Sets up output colors
    var outputColor = extLightingColor;
    var outputAlpha = diffuseSurfaceAlpha;

    equations.SetOutputColorAlpha((outputColor, outputAlpha));
  }

  private void PerformTextureLightingPass_(
      TObj tObj,
      int textureIndex,
      IFixedFunctionEquations<FixedFunctionSource> equations,
      IColorOps colorOps,
      IScalarOps scalarOps,
      ref IColorValue color,
      ref IScalarValue alpha
  ) {
    IColorValue textureColor = equations.CreateOrGetColorInput(
        FixedFunctionSource.TEXTURE_COLOR_0 + textureIndex);
    IScalarValue textureAlpha = equations.CreateOrGetScalarInput(
        FixedFunctionSource.TEXTURE_ALPHA_0 + textureIndex);

    if (tObj.Tev is { } tev) {
      var rawTextureColor = textureColor;
      var rawTextureAlpha = textureAlpha;

      if (tev.Active.CheckFlag(TObjTevActive.COLOR_TEV)) {
        textureColor = colorOps.AddOrSubtractOp(
            tev.ColorOp == TevOp.GX_TEV_ADD,
            ResolveTevColorInput_(
                tev.ColorA, tev, equations, rawTextureColor, rawTextureAlpha),
            ResolveTevColorInput_(
                tev.ColorB, tev, equations, rawTextureColor, rawTextureAlpha),
            ResolveTevColorInput_(
                tev.ColorC, tev, equations, rawTextureColor, rawTextureAlpha),
            ResolveTevColorInput_(
                tev.ColorD, tev, equations, rawTextureColor, rawTextureAlpha),
            ToBiasScalar_(equations, tev.ColorBias),
            ToScaleScalar_(equations, tev.ColorScale));
        textureColor.Clamp = tev.ColorClamp;
      }

      if (tev.Active.CheckFlag(TObjTevActive.ALPHA_TEV)) {
        textureAlpha = scalarOps.AddOrSubtractOp(
            tev.AlphaOp == TevOp.GX_TEV_ADD,
            ResolveTevAlphaInput_(tev.AlphaA, tev, equations, rawTextureAlpha),
            ResolveTevAlphaInput_(tev.AlphaB, tev, equations, rawTextureAlpha),
            ResolveTevAlphaInput_(tev.AlphaC, tev, equations, rawTextureAlpha),
            ResolveTevAlphaInput_(tev.AlphaD, tev, equations, rawTextureAlpha),
            ToBiasScalar_(equations, tev.AlphaBias),
            ToScaleScalar_(equations, tev.AlphaScale));
        textureAlpha.Clamp = tev.AlphaClamp;
      }
    }

    switch (tObj.Flags.GetColorMap()) {
      case ColorMap.NONE:
      case ColorMap.PASS: {
        // As you might guess from the name, does nothing.
        break;
      }
      case ColorMap.ALPHA_MASK: {
        // TODO: Is this right?
        color = colorOps.MixWithScalar(color, textureColor, textureAlpha);
        break;
      }
      case ColorMap.RGB_MASK: {
        // TODO: What should this do?
        break;
      }
      case ColorMap.BLEND: {
        color = colorOps.MixWithConstant(color,
                                         textureColor,
                                         tObj.Blending);
        break;
      }
      case ColorMap.MODULATE: {
        color = colorOps.Multiply(color, textureColor);
        break;
      }
      case ColorMap.REPLACE: {
        color = textureColor;
        break;
      }
      case ColorMap.ADD: {
        color = colorOps.Add(
            color,
            colorOps.MultiplyWithScalar(textureColor, textureAlpha));
        break;
      }
      case ColorMap.SUB: {
        color = colorOps.Subtract(
            color,
            colorOps.MultiplyWithScalar(textureColor, textureAlpha));
        break;
      }
    }

    switch (tObj.Flags.GetAlphaMap()) {
      case AlphaMap.NONE:
      case AlphaMap.PASS: {
        // As you might guess from the name, does nothing.
        break;
      }
      case AlphaMap.ALPHA_MASK: {
        // TODO: What should this do?
        break;
      }
      case AlphaMap.BLEND: {
        alpha = scalarOps.MixWithConstant(
            alpha,
            textureAlpha,
            tObj.Blending);
        break;
      }
      case AlphaMap.MODULATE: {
        alpha = scalarOps.Multiply(alpha, textureAlpha);
        break;
      }
      case AlphaMap.REPLACE: {
        alpha = textureAlpha;
        break;
      }
      case AlphaMap.ADD: {
        alpha = scalarOps.Add(alpha, textureAlpha);
        break;
      }
      case AlphaMap.SUB: {
        alpha = scalarOps.Subtract(alpha, textureAlpha);
        break;
      }
    }
  }

  private static IColorValue ResolveTevColorInput_(
      TObjTevColorIn input,
      TObjTev tev,
      IFixedFunctionEquations<FixedFunctionSource> equations,
      IColorValue texColor,
      IScalarValue texAlpha)
    => input switch {
        TObjTevColorIn.TEXC => texColor,
        TObjTevColorIn.TEXA =>
            equations.ColorOps.MultiplyWithScalar(ColorConstant.ONE, texAlpha),
        TObjTevColorIn.ONE       => ColorConstant.ONE,
        TObjTevColorIn.HALF      => equations.CreateColorConstant(0.5f, 0.5f, 0.5f),
        TObjTevColorIn.ZERO      => ColorConstant.ZERO,
        TObjTevColorIn.KONST_RGB => equations.CreateColorConstant(
            tev.Konst.Rf, tev.Konst.Gf, tev.Konst.Bf),
        TObjTevColorIn.KONST_RRR => equations.CreateColorConstant(
            tev.Konst.Rf, tev.Konst.Rf, tev.Konst.Rf),
        TObjTevColorIn.KONST_GGG => equations.CreateColorConstant(
            tev.Konst.Gf, tev.Konst.Gf, tev.Konst.Gf),
        TObjTevColorIn.KONST_BBB => equations.CreateColorConstant(
            tev.Konst.Bf, tev.Konst.Bf, tev.Konst.Bf),
        TObjTevColorIn.KONST_AAA => equations.CreateColorConstant(
            tev.Konst.Af, tev.Konst.Af, tev.Konst.Af),
        TObjTevColorIn.TEV0_RGB  => equations.CreateColorConstant(
            tev.Tev0.Rf, tev.Tev0.Gf, tev.Tev0.Bf),
        TObjTevColorIn.TEV0_AAA  => equations.CreateColorConstant(
            tev.Tev0.Af, tev.Tev0.Af, tev.Tev0.Af),
        TObjTevColorIn.TEV1_RGB  => equations.CreateColorConstant(
            tev.Tev1.Rf, tev.Tev1.Gf, tev.Tev1.Bf),
        TObjTevColorIn.TEV1_AAA  => equations.CreateColorConstant(
            tev.Tev1.Af, tev.Tev1.Af, tev.Tev1.Af),
        _ => throw new ArgumentOutOfRangeException(nameof(input), input, null),
    };

  private static IScalarValue ResolveTevAlphaInput_(
      TObjTevAlphaIn input,
      TObjTev tev,
      IFixedFunctionEquations<FixedFunctionSource> equations,
      IScalarValue texAlpha)
    => input switch {
        TObjTevAlphaIn.TEXA    => texAlpha,
        TObjTevAlphaIn.ZERO    => ScalarConstant.ZERO,
        TObjTevAlphaIn.KONST_R => equations.CreateScalarConstant(tev.Konst.Rf),
        TObjTevAlphaIn.KONST_G => equations.CreateScalarConstant(tev.Konst.Gf),
        TObjTevAlphaIn.KONST_B => equations.CreateScalarConstant(tev.Konst.Bf),
        TObjTevAlphaIn.KONST_A => equations.CreateScalarConstant(tev.Konst.Af),
        TObjTevAlphaIn.TEV0_A  => equations.CreateScalarConstant(tev.Tev0.Af),
        TObjTevAlphaIn.TEV1_A  => equations.CreateScalarConstant(tev.Tev1.Af),
        _ => throw new ArgumentOutOfRangeException(nameof(input), input, null),
    };

  private static IScalarValue ToBiasScalar_(
      IFixedFunctionEquations<FixedFunctionSource> equations,
      TevBias bias)
    => bias switch {
        TevBias.GX_TB_ZERO    => ScalarConstant.ZERO,
        TevBias.GX_TB_ADDHALF => equations.CreateScalarConstant(0.5f),
        TevBias.GX_TB_SUBHALF => equations.CreateScalarConstant(-0.5f),
        _ => throw new ArgumentOutOfRangeException(nameof(bias), bias, null),
    };

  private static IScalarValue ToScaleScalar_(
      IFixedFunctionEquations<FixedFunctionSource> equations,
      TevScale scale)
    => scale switch {
        TevScale.GX_CS_SCALE_1  => ScalarConstant.ONE,
        TevScale.GX_CS_SCALE_2  => equations.CreateScalarConstant(2f),
        TevScale.GX_CS_SCALE_4  => equations.CreateScalarConstant(4f),
        TevScale.GX_CS_DIVIDE_2 => equations.CreateScalarConstant(0.5f),
        _ => throw new ArgumentOutOfRangeException(nameof(scale), scale, null),
    };
}