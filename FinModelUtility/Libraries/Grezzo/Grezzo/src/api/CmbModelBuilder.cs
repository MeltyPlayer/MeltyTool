using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Numerics;

using fin.animation.keyframes;
using fin.data.dictionaries;
using fin.data.lazy;
using fin.data.queues;
using fin.image;
using fin.image.formats;
using fin.image.util;
using fin.io;
using fin.io.bundles;
using fin.math;
using fin.math.transform;
using fin.model;
using fin.model.impl;
using fin.model.util;
using fin.util.asserts;
using fin.util.enumerables;
using fin.util.sets;

using grezzo.material;
using grezzo.schema.cmb;
using grezzo.schema.cmb.mats;
using grezzo.schema.cmb.skl;
using grezzo.schema.csab;
using grezzo.schema.ctxb;
using grezzo.schema.shpa;

using SixLabors.ImageSharp.PixelFormats;

using Version = grezzo.schema.cmb.Version;
using FinTextureMinFilter = fin.model.TextureMinFilter;
using FinTextureMagFilter = fin.model.TextureMagFilter;
using TextureMagFilter = grezzo.schema.cmb.TextureMagFilter;
using TextureMinFilter = grezzo.schema.cmb.TextureMinFilter;

namespace grezzo.api;

public sealed class CmbModelBuilder {
  public IModel BuildModel(
      IFileBundle fileBundle,
      Cmb cmb,
      IReadOnlyList<Ctxb>? ctxbs = null,
      IReadOnlyList<(string name, Csab csab)>? namesAndCsabs = null,
      IReadOnlyList<(string name, Shpa shpa)>? namesAndShpas = null) {
    var fileSet = new HashSet<IReadOnlyStandaloneFile>();
    var finModel = new ModelImpl {
        FileBundle = fileBundle,
        Files = fileSet,
    };

    this.AddToModel(finModel,
                    fileBundle,
                    fileSet,
                    cmb,
                    ctxbs,
                    namesAndCsabs,
                    namesAndShpas);

    return finModel;
  }

  // TODO: Split these out into separate classes
  public IModel AddToModel(
      ModelImpl finModel,
      IFileBundle fileBundle,
      ISet<IReadOnlyStandaloneFile> fileSet,
      Cmb cmb,
      IReadOnlyList<Ctxb>? ctxbs = null,
      IReadOnlyList<(string name, Csab csab)>? namesAndCsabs = null,
      IReadOnlyList<(string name, Shpa shpa)>? namesAndShpas = null) {
    fileSet.Add(fileBundle.Files);

    var fps = fileBundle is CmbModelFileBundle cmbBundle
        ? cmbBundle.FrameRate
        : 30;

    var finSkin = finModel.Skin;

    // Adds bones
    var cmbBones = cmb.skl.Data.bones;
    var boneChildren = new ListDictionary<Bone, Bone>();
    foreach (var bone in cmbBones) {
      var parentId = bone.parentId;
      if (parentId != -1) {
        boneChildren.Add(cmbBones[parentId], bone);
      }
    }

    var finBones = new IBone[cmbBones.Length];
    var boneQueue =
        new FinTuple2Queue<Bone, IBone?>((cmbBones[0], null));
    while (boneQueue.TryDequeue(out var cmbBone, out var finBoneParent)) {
      var translation = cmbBone.translation;
      var radians = cmbBone.rotation;
      var scale = cmbBone.scale;

      var finBone
          = (finBoneParent ?? finModel.Skeleton.Root).AddChild(
              translation);
      finBone.Transform.SetRotationRadians(radians);
      finBone.Transform.SetScale(scale);
      finBones[cmbBone.id] = finBone;

      if (boneChildren.TryGetList(cmbBone, out var children)) {
        boneQueue.Enqueue(children!.Select(child => (child, finBone)));
      }
    }

    // Adds animations
    if (namesAndCsabs != null) {
      foreach (var (csabName, csab) in namesAndCsabs) {
        var finAnimation = finModel.AnimationManager.AddAnimation();
        finAnimation.Name = csabName;

        finAnimation.FrameCount = HasDuplicateLoopEndpoint_(csab)
            ? (int) csab.Duration
            : 1 + (int) csab.Duration;
        finAnimation.FrameRate = fps;

        foreach (var (boneIndex, anod) in csab.BoneIndexToAnimationNode) {
          var boneTracks = finAnimation.GetOrCreateBoneTracks(
              finBones[boneIndex]);

          var translationsTrack =
              boneTracks.UseSeparateTranslationKeyframesWithTangents(
                  anod.TranslationAxes[0].Keyframes.Count,
                  anod.TranslationAxes[1].Keyframes.Count,
                  anod.TranslationAxes[2].Keyframes.Count);
          var rotationsTrack =
              boneTracks.UseSeparateEulerRadiansKeyframesWithTangents(
                  anod.RotationAxes[0].Keyframes.Count,
                  anod.RotationAxes[1].Keyframes.Count,
                  anod.RotationAxes[2].Keyframes.Count);
          var scalesTrack =
              boneTracks.UseSeparateScaleKeyframesWithTangents(
                  anod.ScaleAxes[0].Keyframes.Count,
                  anod.ScaleAxes[1].Keyframes.Count,
                  anod.ScaleAxes[2].Keyframes.Count);

          for (var i = 0; i < 3; ++i) {
            var translationAxis = anod.TranslationAxes[i];
            foreach (var translation in translationAxis.Keyframes) {
              translationsTrack.Axes[i]
                               .Add(new KeyframeWithTangents<float>(
                                        translation.Time,
                                        translation.Value,
                                        translation.IncomingTangent,
                                        translation.OutgoingTangent));
            }

            var rotationAxis = anod.RotationAxes[i];
            foreach (var rotation in rotationAxis.Keyframes) {
              rotationsTrack.Axes[i]
                            .SetKeyframe(rotation.Time,
                                         rotation.Value,
                                         rotation.IncomingTangent,
                                         rotation.OutgoingTangent);
            }

            var scaleAxis = anod.ScaleAxes[i];
            foreach (var scale in scaleAxis.Keyframes) {
              scalesTrack.Axes[i]
                         .Add(new KeyframeWithTangents<float>(scale.Time,
                                scale.Value,
                                scale.IncomingTangent,
                                scale.OutgoingTangent));
            }
          }
        }
      }
    }

    var cmbTextures = cmb.tex.Data.textures;

    var textureImages = new LazyArray<IImage>(
        cmbTextures.Length,
        imageIndex => {
          var cmbTexture = cmbTextures[imageIndex];
          var textureImage = cmb.TextureImages?[imageIndex];

          IImage image;
          if (textureImage != null) {
            image = textureImage;
          } else {
            var ctxb
                = ctxbs?.FirstOrDefault(ctxb => ctxb.Chunk.Entry.Name ==
                                                cmbTexture.name);
            image = ctxb != null
                ? cmbTexture.GetImageReader()
                            .ReadImage(ctxb.Chunk.Entry.Data)
                : FinImage.Create1x1FromColor(Color.Magenta);
          }

          return image;
        });

    var lazyFinTextures = new LazyDictionary<(TexMapper, TexCoords), IReadOnlyTexture?>(texMapperAndCoords => {
      var (texMapper, texCoords) = texMapperAndCoords;
      var textureId = texMapper.textureId;
      if (textureId == -1) {
        return null;
      }
      
      var cmbTexture = cmb.tex.Data.textures[textureId];

      var rawTextureImage = textureImages[textureId];

      // TODO: Is this logic possibly right????
      IImage textureImage;
      if (TransparencyTypeUtil.GetTransparencyType(rawTextureImage) !=
          TransparencyType.OPAQUE ||
          !CmbFixedFunctionMaterial.USE_JANKY_TRANSPARENCY) {
        textureImage = rawTextureImage;
      } else {
        var backgroundColor = texMapper.BorderColor;

        var processedImage = new Rgba32Image(
            rawTextureImage.PixelFormat,
            rawTextureImage.Width,
            rawTextureImage.Height);
        textureImage = processedImage;

        rawTextureImage.Access(srcGetHandler => {
          using var dstLock = processedImage.Lock();
          var dstPtr = dstLock.Pixels;
          for (var y = 0; y < rawTextureImage.Height; y++) {
            for (var x = 0; x < rawTextureImage.Width; x++) {
              srcGetHandler(x,
                            y,
                            out var r,
                            out var g,
                            out var b,
                            out var a);

              if (r == backgroundColor.Rb &&
                  g == backgroundColor.Gb &&
                  b == backgroundColor.Bb) {
                a = 0;
              }

              dstPtr[y * rawTextureImage.Width + x] = new Rgba32(r, g, b, a);
            }
          }
        });
      }

      var finTexture = finModel.MaterialManager.CreateTexture(textureImage);
      finTexture.Name = cmbTexture.name;
      finTexture.WrapModeU = this.CmbToFinWrapMode(texMapper.wrapS);
      finTexture.WrapModeV = this.CmbToFinWrapMode(texMapper.wrapT);
      finTexture.MinFilter =
          texMapper.minFilter switch {
              TextureMinFilter.Nearest =>
                  FinTextureMinFilter.NEAR,
              TextureMinFilter.Linear =>
                  FinTextureMinFilter.LINEAR,
              TextureMinFilter
                      .NearestMipmapNearest =>
                  FinTextureMinFilter
                      .NEAR_MIPMAP_NEAR,
              TextureMinFilter
                      .LinearMipmapNearest =>
                  FinTextureMinFilter
                      .LINEAR_MIPMAP_NEAR,
              TextureMinFilter
                      .NearestMipmapLinear =>
                  FinTextureMinFilter
                      .NEAR_MIPMAP_LINEAR,
              TextureMinFilter
                      .LinearMipmapLinear =>
                  FinTextureMinFilter
                      .LINEAR_MIPMAP_LINEAR,
              _ => throw new ArgumentOutOfRangeException()
          };
      finTexture.MagFilter =
          texMapper.magFilter switch {
              TextureMagFilter.Nearest =>
                  FinTextureMagFilter.NEAR,
              TextureMagFilter.Linear =>
                  FinTextureMagFilter.LINEAR,
              _ => throw new ArgumentOutOfRangeException()
          };
      finTexture.LodBias = texMapper.lodBias;
      finTexture.MinLod = texMapper.minLodBias;
      finTexture.UvIndex = texCoords.coordinateIndex;
      finTexture.BorderColor = texMapper.BorderColor;

      finTexture.UvType =
          texCoords.mappingMethod ==
          TextureMappingType.UvCoordinateMap
              ? UvType.STANDARD
              : UvType.SPHERICAL;

      // TODO: Better way to specify this??
      if (texCoords.scale.Y == 2 &&
          texMapper.wrapT == TextureWrapMode.Mirror) {
        texCoords.translation = texCoords.translation with {
            Y = texCoords.translation.Y - 1
        };
      }

      finTexture.TextureTransform
                .SetTranslation2d(texCoords.translation.X,
                                  texCoords.translation.Y)
                .SetRotationRadians2d(texCoords.rotation)
                .SetScale2d(texCoords.scale.X,
                            texCoords.scale.Y);

      // TODO: Use LUTs/Distribution in specular calculation

      return finTexture;
    });

    var lazyFinMaterials =
        new LazyDictionary<(int, bool hasVertexColors),
            IMaterial>(indexAndHasVertexColors => new CmbFixedFunctionMaterial(
                           finModel,
                           cmb,
                           indexAndHasVertexColors.Item1,
                           indexAndHasVertexColors.hasVertexColors,
                           lazyFinTextures).Material);

    // Creates meshes
    var verticesByIndex = new ListDictionary<int, IVertex>();

    var currentVertexIndex = 0;

    // Adds meshes
    var sklm = cmb.sklm.Data;
    foreach (var cmbMesh in sklm.mshs.Meshes) {
      var shape = sklm.shapes.shapes[cmbMesh.shapeIndex];

      uint vertexCount = 0;
      var meshIndices = new List<uint>();
      foreach (var pset in shape.primitiveSets) {
        foreach (var index in pset.primitive.indices) {
          meshIndices.Add(index);
          vertexCount = Math.Max(vertexCount, index);
        }
      }

      ++vertexCount;

      var preproject = new bool?[vertexCount];
      var skinningModes = new SkinningMode?[vertexCount];
      foreach (var pset in shape.primitiveSets) {
        foreach (var index in pset.primitive.indices) {
          skinningModes[index] = pset.skinningMode;
          preproject[index] = pset.skinningMode != SkinningMode.Smooth;
        }
      }

      // Gets flags
      var inc = 1;
      var hasNrm = shape.vertFlags.GetBit(inc++);
      if (cmb.header.version > Version.OCARINA_OF_TIME_3D) {
        // Skip "HasTangents" for now
        inc++;
      }

      var hasClr = shape.vertFlags.GetBit(inc++);
      var hasUv0 = shape.vertFlags.GetBit(inc++);
      var hasUv1 = shape.vertFlags.GetBit(inc++);
      var hasUv2 = shape.vertFlags.GetBit(inc++);
      var hasBi = shape.vertFlags.GetBit(inc++);
      var hasBw = shape.vertFlags.GetBit(inc++);

      var material = lazyFinMaterials[(cmbMesh.materialIndex, hasClr)];
      var needsUv0 = material?.Textures.Any(t => t.UvIndex == 0) ?? false;
      var needsUv1 = material?.Textures.Any(t => t.UvIndex == 1) ?? false;
      var needsUv2 = material?.Textures.Any(t => t.UvIndex == 2) ?? false;

      var finMesh = finSkin.AddMesh();

      // Get vertices
      var finVertices = new IVertex[vertexCount];

      var positionEnumerator =
          DataTypeUtil.Read(cmb.vatr.position, shape.position, 3)
                      .SeparateTriplets()
                      .ToMemoryEnumerator();
      var normalEnumerator =
          DataTypeUtil.Read(cmb.vatr.normal, shape.normal, 3)
                      .SeparateTriplets()
                      .ToMemoryEnumerator();
      var colorEnumerator =
          DataTypeUtil.Read(cmb.vatr.color, shape.color, 4)
                      .Select(v => (byte) (255 * v))
                      .SeparateQuadruplets()
                      .ToMemoryEnumerator();
      var uv0Enumerator =
          DataTypeUtil.Read(cmb.vatr.uv0, shape.uv0, 2)
                      .SeparatePairs()
                      .ToMemoryEnumerator();
      var uv1Enumerator =
          DataTypeUtil.Read(cmb.vatr.uv1, shape.uv1, 2)
                      .SeparatePairs()
                      .ToMemoryEnumerator();
      var uv2Enumerator =
          DataTypeUtil.Read(cmb.vatr.uv2, shape.uv2, 2)
                      .SeparatePairs()
                      .ToMemoryEnumerator();

      var boneWeightEnumerator
          = new BoneWeightMemoryEnumerator(cmb,
                                           shape,
                                           hasBi,
                                           hasBw,
                                           finBones);

      for (var i = 0; i < vertexCount; ++i) {
        var position = positionEnumerator.TryMoveNextAndGetCurrent();

        var finVertex = finSkin.AddVertex(position.X, position.Y, position.Z);
        finVertices[i] = finVertex;

        var index = (ushort) (shape.position.Start / 3 + i);
        verticesByIndex.Add(index, finVertex);

        if (hasNrm) {
          var normal = normalEnumerator.TryMoveNextAndGetCurrent();
          finVertex.SetLocalNormal(normal.X, normal.Y, normal.Z);
        }

        if (hasClr) {
          var color = colorEnumerator.TryMoveNextAndGetCurrent();
          finVertex.SetColorBytes(color.X, color.Y, color.Z, color.W);
        }

        if (hasUv0) {
          var uv0 = uv0Enumerator.TryMoveNextAndGetCurrent();
          finVertex.SetUv(0, uv0.X, 1 - uv0.Y);
        } else if (needsUv0) {
          finVertex.SetUv(0, Vector2.Zero);
        }

        if (hasUv1) {
          var uv1 = uv1Enumerator.TryMoveNextAndGetCurrent();
          finVertex.SetUv(1, uv1.X, 1 - uv1.Y);
        } else if (needsUv1) {
          finVertex.SetUv(1, Vector2.Zero);
        }

        if (hasUv2) {
          var uv2 = uv2Enumerator.TryMoveNextAndGetCurrent();
          finVertex.SetUv(2, uv2.X, 1 - uv2.Y);
        } else if (needsUv2) {
          finVertex.SetUv(2, Vector2.Zero);
        }

        var preprojectMode = preproject[i].Value
            ? VertexSpace.RELATIVE_TO_BONE
            : VertexSpace.RELATIVE_TO_WORLD;

        boneWeightEnumerator.TryMoveNextBones(
            out var bones,
            out var single);

        var boneCount = single ? 1 : shape.boneDimensions;

        if (hasBw) {
          var totalWeight = 0f;
          var boneWeights = new List<BoneWeight>();

          boneWeightEnumerator.TryMoveNextWeights(out var weightValues);

          for (var j = 0; j < boneCount; ++j) {
            var weight = weightValues[j];
            totalWeight += weight;

            if (weight > 0) {
              var bone = bones[j];
              var boneWeight = new BoneWeight(bone, null, weight);

              boneWeights.Add(boneWeight);
            }
          }

          Asserts.True(boneWeights.Count > 0);
          Asserts.True(Math.Abs(1 - totalWeight) < .0001);
          finVertex.SetBoneWeights(
              finSkin.GetOrCreateBoneWeights(preprojectMode,
                                             boneWeights.ToArray()));
        } else {
          finVertex.SetBoneWeights(
              finSkin.GetOrCreateBoneWeights(preprojectMode, bones[0]));
        }
      }

      // Adds faces. Thankfully, it's all just triangles!
      var triangleVertices = meshIndices
                             .Select(meshIndex => finVertices[meshIndex])
                             .ToArray();
      finMesh.AddTriangles(triangleVertices)
             .SetMaterial(material)
             .SetVertexOrder(VertexOrder.COUNTER_CLOCKWISE);
    }

    // Adds morph targets
    if (namesAndShpas != null) {
      foreach (var (shpaName, shpa) in namesAndShpas) {
        var shpaIndexToPosi =
            shpa.Posi.Data.Values
                .Select((posi, i) => (shpa.IdxsSection.Data.Indices[i], posi))
                .ToDictionary(indexAndPosi => indexAndPosi.Item1,
                              indexAndPosi => indexAndPosi.posi);
        var shpaIndexToNorm =
            shpa.Norm.Data.Values
                .Select((norm, i) => (shpa.IdxsSection.Data.Indices[i], norm))
                .ToDictionary(indexAndNorm => indexAndNorm.Item1,
                              indexAndNorm => indexAndNorm.norm);

        var morphTarget = finModel.AnimationManager.AddMorphTarget();
        morphTarget.Name = shpaName;

        foreach (var (index, position) in shpaIndexToPosi) {
          if (!verticesByIndex.TryGetList(index, out var finVertices)) {
            continue;
          }

          foreach (var finVertex in finVertices) {
            morphTarget.SetNewLocalPosition(finVertex,
                                            new Vector3(position.X,
                                              position.Y,
                                              position.Z));
          }
        }

        foreach (var (index, normal) in shpaIndexToNorm) {
          if (!verticesByIndex.TryGetList(index, out var finVertices)) {
            continue;
          }

          foreach (var finVertex in finVertices) {
            morphTarget.SetNewLocalNormal(
                finVertex,
                new Vector3(normal.NrmX, normal.NrmY, normal.NrmZ));
          }
        }
      }
    }

    return finModel;
  }

  public WrapMode CmbToFinWrapMode(TextureWrapMode cmbMode)
    => cmbMode switch {
        TextureWrapMode.ClampToBorder => WrapMode.CLAMP,
        TextureWrapMode.Repeat        => WrapMode.REPEAT,
        TextureWrapMode.ClampToEdge   => WrapMode.CLAMP,
        TextureWrapMode.Mirror        => WrapMode.MIRROR_REPEAT,
        _                             => throw new ArgumentOutOfRangeException(nameof(cmbMode), cmbMode, null)
    };

  private static bool HasDuplicateLoopEndpoint_(Csab csab) {
    if (csab.Duration == 0) {
      return false;
    }

    var hasAnimatedTrack = false;
    foreach (var (_, anod) in csab.BoneIndexToAnimationNode) {
      for (var i = 0; i < 3; ++i) {
        if (!CheckTrack_(anod.TranslationAxes[i], false, csab.Duration, ref hasAnimatedTrack) ||
            !CheckTrack_(anod.RotationAxes[i], true, csab.Duration, ref hasAnimatedTrack) ||
            !CheckTrack_(anod.ScaleAxes[i], false, csab.Duration, ref hasAnimatedTrack)) {
          return false;
        }
      }
    }

    return hasAnimatedTrack;

    static bool CheckTrack_(
        CsabTrack track,
        bool isRotation,
        uint duration,
        ref bool hasAnimatedTrack) {
      var kfs = track.Keyframes;
      if (kfs.Count <= 1) {
        return true;
      }

      hasAnimatedTrack = true;
      var first = kfs[0];
      var last = kfs[^1];
      if (first.Time != 0 || last.Time != duration) {
        return false;
      }

      var delta = last.Value - first.Value;
      if (isRotation) {
        delta = MathF.IEEERemainder(delta, 2 * MathF.PI);
      }

      return MathF.Abs(delta) <= 1e-3f;
    }
  }
}