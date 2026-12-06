using System.Drawing;
using System.Numerics;

using fin.animation.keyframes;
using fin.data.dictionaries;
using fin.data.lazy;
using fin.data.parallel;
using fin.data.queues;
using fin.image;
using fin.io;
using fin.model;
using fin.model.impl;
using fin.model.io.importers;
using fin.model.util;
using fin.util.enumerables;

using modl.schema.anim;
using modl.schema.anim.bw1;
using modl.schema.anim.bw2;
using modl.schema.modl;
using modl.schema.modl.bw1;
using modl.schema.modl.bw1.node;
using modl.schema.modl.bw2;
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
    var model = new ModelImpl<Normal1Color1UvVertexImpl>(
        (index, position) => new Normal1Color1UvVertexImpl(index, position)) {
        FileBundle = modelFileBundle,
        Files = files,
    };
    var finMesh = model.Skin.AddMesh();

    var finBones = new IBone[bwModel.Nodes.Count];
    var finBonesByModlNode = new Dictionary<IBwNode, IBone>();
    var finBonesByIdentifier = new Dictionary<string, List<IBone>>();

    var levelDir = modlFile.AssertGetParent();
    var baseLevelDir = levelDir.AssertGetParent();

    var texrFilesByName = new Dictionary<string, IReadOnlyStandaloneFile>();
    foreach (var texrFile in new[] { levelDir, baseLevelDir }.SelectMany(d => d.GetFilesWithFileType(".texr", true))) {
      texrFilesByName.TryAdd(texrFile.NameWithoutExtension.ToString(), texrFile);
    }

    var textureImagesByName
        = ParallelUtil.ToDictionaryParallelized(
            bwModel.Nodes.SelectMany(n => n.Materials)
                   .SelectMany(m => m.Texture1.Yield().Concat(m.Texture2))
                   .Where(t => t != "")
                   .Distinct()
                   .ToArray(),
            textureName => textureName,
            textureName => {
              if (texrFilesByName.TryGetValue(textureName,
                                              out var textureFile)) {
                files.Add(textureFile);
                var texr = gameVersion == GameVersion.BW2
                    ? (ITexr) textureFile.ReadNew<Gtxd>()
                    : textureFile.ReadNew<Text>();
                return texr.Image;
              }

              return FinImage.Create1x1FromColor(Color.Magenta);
            });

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

      foreach (var animFile in animFiles ?? Array.Empty<ISystemFile>()) {
        AddAnimFileToModel_(model,
                            animFile,
                            gameVersion,
                            flipSign,
                            finBonesByIdentifier);
      }

      var lazyFinTextures = new LazyCaseInvariantStringDictionary<IReadOnlyTexture>(
          textureName => {
            var image = textureImagesByName[textureName];

            var finTexture = model.MaterialManager.CreateTexture(image);
            finTexture.Name = textureName;

            // TODO: Need to handle wrapping
            finTexture.WrapModeU = WrapMode.REPEAT;
            finTexture.WrapModeV = WrapMode.REPEAT;

            return finTexture;
          });

      var lazyFinMaterials
          = new LazyCaseInvariantStringDictionary<IReadOnlyMaterial>(
              texture1Name => {
                var finTexture = lazyFinTextures[texture1Name];
                return model.MaterialManager.AddTextureMaterial(finTexture);
              });

      foreach (var modlNode in bwModel.Nodes) {
        if (modlNode.IsHidden) {
          continue;
        }

        var finMaterials
            = modlNode
              .Materials
              .Select(modlMaterial => lazyFinMaterials[modlMaterial.Texture1])
              .ToArray();

        foreach (var modlMesh in modlNode.Meshes) {
          var finMaterial = finMaterials[modlMesh.MaterialIndex];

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
      IDictionary<string, List<IBone>> finBonesByIdentifier) {
    var anim = gameVersion switch {
        GameVersion.BW1 => (IAnim) animFile.ReadNew<Bw1Anim>(
            Endianness.BigEndian),
        GameVersion.BW2 => animFile.ReadNew<Bw2Anim>(
            Endianness.BigEndian)
    };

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

    // Each modl node binds to the FIRST matching anim bone by WeirdId; duplicate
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
}