using fin.animation.keyframes;
using fin.data.dictionaries;
using fin.data.lazy;
using fin.data.nodes;
using fin.data.queues;
using fin.io;
using fin.math.rotations;
using fin.math.transform;
using fin.model;
using fin.model.impl;
using fin.model.io.importers;
using fin.model.util;

using level5.material;
using level5.schema;

using OpenTK.Mathematics;

using schema.binary;

using Quaternion = System.Numerics.Quaternion;


namespace level5.api;

public sealed class XcModelImporter : IModelImporter<XcModelImporter, XcModelFileBundle> {
  public IModel Import(XcModelFileBundle modelFileBundle) {
    var endianness = Endianness.LittleEndian;

    var modelDirectory = modelFileBundle.ModelDirectory;
    var modelResourceFile =
        new Resource(modelDirectory.GetFilesWithFileType(".bin").Single());

    var model = new ModelImpl {
        FileBundle = modelFileBundle,
        Files = modelFileBundle.Files.ToHashSet()
    };

    var finBoneByHash = new Dictionary<uint, IBone>();
    var finBoneByName = new Dictionary<string, IBone>();
    {
      var mbnFiles = modelDirectory.GetFilesWithFileType(".mbn").ToArray();
      if (mbnFiles.Any()) {
        var mbns = mbnFiles
                   .Select(mbnFile => mbnFile.ReadNew<Mbn>(endianness))
                   .ToArray();
        var mbnNodeList =
            mbns.Where(mbn => mbn.Id != mbn.ParentId)
                .DistinctBy(mbn => mbn.Id)
                .Select(mbn => new TreeNode<Mbn> {Value = mbn})
                .ToArray();
        var mbnByIndex =
            mbnNodeList.ToDictionary(node => node.Value.Id);

        foreach (var mbnNode in mbnNodeList) {
          var mbn = mbnNode.Value;
          if (mbn.ParentId == 0) {
            continue;
          }

          mbnNode.Parent = mbnByIndex[mbn.ParentId];
        }

        var rootMbnNodes =
            mbnNodeList.Where(node => node.Value.ParentId == 0);

        var mbnQueue =
            new FinTuple2Queue<ITreeNode<Mbn>, IBone>(
                rootMbnNodes.Select(
                    node => ((ITreeNode<Mbn>) node, model.Skeleton.Root)));
        while (mbnQueue.TryDequeue(out var mbnNode, out var parentBone)) {
          var mbn = mbnNode.Value;

          var bone = parentBone.AddChild(mbn.Position);
          bone.Name = modelResourceFile.GetResourceName(mbn.Id);

          var mat3 = mbn.RotationMatrix3;
          var matrix = new Matrix3(mat3[0],
                                   mat3[1],
                                   mat3[2],
                                   mat3[3],
                                   mat3[4],
                                   mat3[5],
                                   mat3[6],
                                   mat3[7],
                                   mat3[8]);
          var openTkQuaternion = matrix.ExtractRotation();
          var quaternion = new Quaternion(openTkQuaternion.X,
                                          openTkQuaternion.Y,
                                          openTkQuaternion.Z,
                                          openTkQuaternion.W);
          var eulerRadians = QuaternionUtil.ToEulerRadians(quaternion);
          bone.Transform.SetRotationRadians(eulerRadians);

          var scale = mbn.Scale;
          bone.Transform.SetScale(scale);

          finBoneByHash[mbn.Id] = bone;
          finBoneByName[bone.Name] = bone;

          mbnQueue.Enqueue(
              mbnNode.ChildNodes.Select(childNode => (childNode, bone)));
        }
      }
    }

    var shaderLibrary = new XcCombinerGenerator().ResolveShaderLibrary(modelDirectory);
    var usedMaterialNames = new HashSet<string>();
    var loadedPartHashes = new HashSet<uint>();
    var prmsByAnimationReferenceHash = new ListDictionary<uint, IMesh>();

    void ImportPrmDirectory(
        IReadOnlyTreeDirectory dir,
        bool isBaseDirectory,
        (IReadOnlyTreeFile File, Prm Prm)[]? preloadedPrms = null) {
      var resFiles = dir.GetFilesWithFileType(".bin").ToArray();
      if (resFiles.Length != 1) {
        return;
      }

      var resourceFile = new Resource(resFiles[0]);
      var xiFiles = dir.GetFilesWithFileType(".xi").ToArray();
      var lazyTextures = new LazyCaseInvariantStringDictionary<ITexture>(
          textureName => {
            var textureIndex = resourceFile.TextureNames.IndexOf(textureName);
            var xiFile = xiFiles[textureIndex];

            var xi = new Xi();
            xi.Open(xiFile);

            var image = xi.ToBitmap();
            var texture = model.MaterialManager.CreateTexture(image);
            texture.Name = textureName;

            return texture;
          });

      var mtrFiles = dir.GetFilesWithFileType(".mtr")
                        .OrderBy(f => f.Name.ToString())
                        .ToArray();
      var combinerGenerator = new XcCombinerGenerator();
      var materialCache =
          new Dictionary<(string MaterialName, uint ShaderHash), IMaterial>();

      IMaterial GetOrCreateMaterial(string materialName, uint shaderProgramHash) {
        var key = (materialName, shaderProgramHash);
        if (materialCache.TryGetValue(key, out var cached)) {
          return cached;
        }

        var binMaterialIndex = -1;
        for (var i = 0; i < resourceFile.Materials.Count; i++) {
          if (resourceFile.Materials[i].Name == materialName) {
            binMaterialIndex = i;
            break;
          }
        }
        var binMaterial = binMaterialIndex >= 0
            ? resourceFile.Materials[binMaterialIndex]
            : resourceFile.Materials.Single(mat => mat.Name == materialName);
        var mtr = binMaterialIndex >= 0 && binMaterialIndex < mtrFiles.Length
            ? new Mtr(mtrFiles[binMaterialIndex])
            : null;
        var finTexture = lazyTextures[binMaterial.TexName];

        var preferredName = isBaseDirectory
            ? binMaterial.Name
            : $"{dir.Name}_{binMaterial.Name}";
        var resolvedName = preferredName;
        if (!usedMaterialNames.Add(resolvedName)) {
          resolvedName = $"{preferredName}_0x{shaderProgramHash:X8}";
          while (!usedMaterialNames.Add(resolvedName)) {
            resolvedName += "_";
          }
        }

        var finMaterial = combinerGenerator.GenerateMaterial(
            model,
            resolvedName,
            shaderProgramHash,
            mtr,
            [finTexture],
            shaderLibrary.Programs,
            shaderLibrary.Luts);
        materialCache[key] = finMaterial;
        return finMaterial;
      }

      var prms = preloadedPrms ??
                 dir.GetFilesWithFileType(".prm")
                    .Select(f => (f, new Prm(f)))
                    .ToArray();
      foreach (var (_, prm) in prms) {
        loadedPartHashes.Add(prm.PartNameHash);

        var finMaterial =
            GetOrCreateMaterial(prm.MaterialName, prm.ShaderProgramHash);

        var mesh = model.Skin.AddMesh();
        mesh.Name = prm.Name;
        mesh.DefaultDisplayState =
            !isBaseDirectory || IsHiddenByDefaultPartName(prm.Name)
                ? MeshDisplayState.HIDDEN
                : MeshDisplayState.VISIBLE;

        foreach (var hash in prm.AnimationReferenceHashes) {
          prmsByAnimationReferenceHash.Add(hash, mesh);
        }

        var finVertices = new List<IVertex>();
        foreach (var prmVertex in prm.Vertices) {
          var position = prmVertex.Pos;
          var finVertex =
              model.Skin.AddVertex(position.X, position.Y, position.Z);

          var uv = prmVertex.Uv0;
          finVertex.SetUv(uv.X, uv.Y);

          var normal = prmVertex.Nrm;
          finVertex.SetLocalNormal(normal.X, normal.Y, normal.Z);

          var color = prmVertex.Clr;
          finVertex.SetColor(color);

          var prmBones = prmVertex.Bones;
          if (prmBones != null) {
            var boneWeightList = new List<BoneWeight>();
            for (var b = 0; b < 4; ++b) {
              var boneId = prmVertex.Bones[b];
              var weight = prmVertex.Weights[b];

              if (!finBoneByHash.TryGetValue(boneId, out var finBone)) {
                continue;
              }

              boneWeightList.Add(new BoneWeight(finBone, null, weight));
            }

            if (boneWeightList.Count > 0) {
              var boneWeights =
                  model.Skin.GetOrCreateBoneWeights(
                      VertexSpace.RELATIVE_TO_BONE,
                      boneWeightList.ToArray());
              finVertex.SetBoneWeights(boneWeights);
            }
          }

          finVertices.Add(finVertex);
        }

        var finTriangleVertices = prm.Triangles
                                     .Select(vertexIndex =>
                                                 finVertices[(int) vertexIndex])
                                     .ToArray();
        var triangles = mesh.AddTriangles(finTriangleVertices);
        triangles.SetMaterial(finMaterial);
      }
    }

    // Parse animations once upfront so expression-swap PRMs can be filtered to hashes actually animated.
    var parsedAnimations = new List<Mtn2>();
    var referencedVisibilityHashes = new HashSet<uint>();
    foreach (var animationDirectory in modelFileBundle.AnimationDirectories ?? []) {
      foreach (var mtn2File in animationDirectory.GetFilesWithFileType(".mtn2")) {
        var mtn2 = new Mtn2();
        mtn2.Open(mtn2File);
        parsedAnimations.Add(mtn2);
        foreach (var (hash, _) in mtn2.Somethings.GetPairs()) {
          referencedVisibilityHashes.Add(hash);
        }
      }
    }

    // Adds base model geometry and any sibling expression-swap PRMs referenced by animations.
    ImportPrmDirectory(modelDirectory, isBaseDirectory: true);

    var visitedDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
        modelDirectory.FullPath,
    };
    foreach (var animDir in modelFileBundle.AnimationDirectories ?? []) {
      if (!visitedDirs.Add(animDir.FullPath)) {
        continue;
      }

      var dirPrmFiles = animDir.GetFilesWithFileType(".prm").ToArray();
      if (dirPrmFiles.Length == 0) {
        continue;
      }

      var preloadedPrms = dirPrmFiles.Select(f => (File: f, Prm: new Prm(f))).ToArray();
      if (preloadedPrms.Any(p => loadedPartHashes.Contains(p.Prm.PartNameHash))) {
        continue;
      }

      var referencedPrms = preloadedPrms
          .Where(p => p.Prm.AnimationReferenceHashes.Any(referencedVisibilityHashes.Contains))
          .ToArray();
      if (referencedPrms.Length == 0) {
        continue;
      }

      var hasAllWeightedBones = referencedPrms.All(
          p => p.Prm.Vertices.All(
              v => v.Bones == null ||
                   Enumerable.Range(0, 4).All(
                       b => v.Weights[b] == 0 ||
                            finBoneByHash.ContainsKey(v.Bones[b]))));
      if (!hasAllWeightedBones) {
        continue;
      }

      ImportPrmDirectory(animDir, isBaseDirectory: false, referencedPrms);
    }

    // Adds animations
    {
      foreach (var mtn2 in parsedAnimations) {
            var anim = mtn2.Anim;

            var finAnimation = model.AnimationManager.AddAnimation();
            finAnimation.Name = anim.Name;
            finAnimation.FrameRate = 30;
            finAnimation.FrameCount = anim.FrameCount;

            foreach (var (animationReferenceHash, framesAndValues) in mtn2
                         .Somethings.GetPairs()) {
              if (!prmsByAnimationReferenceHash.TryGetList(
                      animationReferenceHash,
                      out var meshes)) {
                continue;
              }

              foreach (var mesh in meshes) {
                var meshTracks = finAnimation.AddMeshTracks(mesh);
                var displayStates = meshTracks.DisplayStates;

                foreach (var frameAndValue in framesAndValues) {
                  // ExeFS VA 0x0023296C / 0x0026B6D4 / 0x00268954:
                  // Runtime skips draw when visibility bit == 0, draws when == 1.
                  // Hashes match prm.AnimationReferenceHashes[3] (CRC32C of part name);
                  // unmatched hashes come from bones (e.g. c211/002.mtn2) or external
                  // expression swap archives (e.g. c102_01..18) layered at runtime.
                  var (frame, value) = frameAndValue;

                  var displayState = (MeshDisplayState?) null;
                  if (value == 1) {
                    displayState = MeshDisplayState.VISIBLE;
                  } else if (value == 0) {
                    displayState = MeshDisplayState.HIDDEN;
                  }

                  if (displayState != null) {
                    displayStates.SetKeyframe(frame, displayState.Value);
                  }
                }
              }
            }

            foreach (var transformNode in anim.TransformNodes) {
              if (!finBoneByHash.TryGetValue(transformNode.Hash,
                                              out var finBone)) {
                continue;
              }

              var finBoneTracks = finAnimation.GetOrCreateBoneTracks(finBone);
              var positions = finBoneTracks
                  .UseSeparateTranslationKeyframesWithTangents();
              var rotations = finBoneTracks
                  .UseSeparateEulerRadiansKeyframesWithTangents();
              var scales =
                  finBoneTracks.UseSeparateScaleKeyframesWithTangents();

              foreach (var mtnTrack in transformNode.Tracks.Values) {
                foreach (var mtnKey in mtnTrack.Keys.Keys) {
                  var frame = (int) mtnKey.Frame;
                  var value = mtnKey.Value;

                  var inTan = mtnKey.InTan;
                  var outTan = mtnKey.OutTan;

                  if (mtnTrack.Type.IsTranslation(out var translationAxis)) {
                    positions.Axes[translationAxis]
                             .Add(new KeyframeWithTangents<float>(
                                      frame,
                                      value,
                                      inTan,
                                      outTan));
                  } else if (mtnTrack.Type.IsRotation(out var rotationAxis)) {
                    rotations.Axes[rotationAxis]
                             .SetKeyframe(
                                 frame,
                                 value,
                                 inTan,
                                 outTan);
                  } else if (mtnTrack.Type.IsScale(out var scaleAxis)) {
                    scales.Axes[scaleAxis]
                          .Add(new KeyframeWithTangents<float>(frame,
                                 value,
                                 inTan,
                                 outTan));
                  } else {
                    throw new NotSupportedException();
                  }
                }
              }
            }
      }
    }

    return model;
  }

  /// <summary>
  ///   Determines whether a PRM mesh is an alternate pose, high-detail swap,
  ///   optional prop, or non-neutral mouth variant that should start hidden
  ///   when no explicit animation visibility track toggles it on (e.g. when
  ///   body/pose .mtn2 clips omit face/prop tracks because PLvPW layers body,
  ///   mouth, and idle animations across concurrent slots).
  /// </summary>
  private static bool IsHiddenByDefaultPartName(string prmName) {
    var dotIndex = prmName.IndexOf('.');
    var part = dotIndex >= 0 ? prmName.AsSpan(dotIndex + 1) : prmName.AsSpan();

    if (part.EndsWith("_H", StringComparison.Ordinal) ||
        part.StartsWith("op_", StringComparison.Ordinal) ||
        part.Equals("paper", StringComparison.Ordinal)) {
      return true;
    }

    // Alternate expression mouths (_00_A, _00_IE, _00_U0, _00_UO, _00_Gi) vs base (_00_N, _00_eye).
    if (part.StartsWith("_00_", StringComparison.Ordinal) &&
        !part.Equals("_00_N", StringComparison.Ordinal) &&
        !part.Equals("_00_eye", StringComparison.Ordinal)) {
      return true;
    }

    // Embedded non-_00_ expression swaps (_01_eye, _01_ikari_N, _02_odoroki_N, etc.).
    if (part.Length >= 4 &&
        part[0] == '_' &&
        char.IsAsciiDigit(part[1]) &&
        char.IsAsciiDigit(part[2]) &&
        part[3] == '_' &&
        !(part[1] == '0' && part[2] == '0')) {
      return true;
    }

    // Non-zero zero-padded numbered swap variants (_01.._99, Lhand01..02, katana01).
    if (part.Length >= 2 &&
        char.IsAsciiDigit(part[^1]) &&
        char.IsAsciiDigit(part[^2]) &&
        !(part[^2] == '0' && part[^1] == '0')) {
      return true;
    }

    return false;
  }
}