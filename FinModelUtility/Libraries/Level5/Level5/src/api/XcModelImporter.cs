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

    var xiFiles = modelDirectory.GetFilesWithFileType(".xi").ToArray();
    var lazyTextures = new LazyCaseInvariantStringDictionary<ITexture>(
        textureName => {
          var textureIndex =
              modelResourceFile.TextureNames.IndexOf(textureName);
          var xiFile = xiFiles[textureIndex];

          var xi = new Xi();
          xi.Open(xiFile);

          var image = xi.ToBitmap();
          var texture = model.MaterialManager.CreateTexture(image);
          texture.Name = textureName;

          return texture;
        });

    var mtrFiles = modelDirectory.GetFilesWithFileType(".mtr")
                                 .OrderBy(f => f.Name.ToString())
                                 .ToArray();
    var combinerGenerator = new XcCombinerGenerator();
    var shaderLibrary = combinerGenerator.ResolveShaderLibrary(modelDirectory);
    var materialCache = new Dictionary<(string MaterialName, uint ShaderHash), IMaterial>();
    var usedMaterialNames = new HashSet<string>();

    IMaterial GetOrCreateMaterial(string materialName, uint shaderProgramHash) {
      var key = (materialName, shaderProgramHash);
      if (materialCache.TryGetValue(key, out var cached)) {
        return cached;
      }

      var binMaterialIndex = -1;
      for (var i = 0; i < modelResourceFile.Materials.Count; i++) {
        if (modelResourceFile.Materials[i].Name == materialName) {
          binMaterialIndex = i;
          break;
        }
      }
      var binMaterial = binMaterialIndex >= 0
          ? modelResourceFile.Materials[binMaterialIndex]
          : modelResourceFile.Materials.Single(mat => mat.Name == materialName);
      var mtr = binMaterialIndex >= 0 && binMaterialIndex < mtrFiles.Length
          ? new Mtr(mtrFiles[binMaterialIndex])
          : null;
      var finTexture = lazyTextures[binMaterial.TexName];

      var resolvedName = usedMaterialNames.Add(binMaterial.Name)
          ? binMaterial.Name
          : $"{binMaterial.Name}_0x{shaderProgramHash:X8}";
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

    // Adds vertices
    ListDictionary<uint, IMesh> prmsByAnimationReferenceHash = new();
    {
      var prmFiles = modelDirectory.GetFilesWithFileType(".prm").ToArray();
      if (prmFiles.Any()) {
        foreach (var prmFile in prmFiles) {
          var prm = new Prm(prmFile);

          var shaderProgramHash = prm.AnimationReferenceHashes.Length > 2
              ? prm.AnimationReferenceHashes[2]
              : 0;
          var finMaterial = GetOrCreateMaterial(prm.MaterialName, shaderProgramHash);

          var mesh = model.Skin.AddMesh();
          mesh.Name = prm.Name;
          mesh.DefaultDisplayState = IsHiddenByDefaultPartName(prm.Name)
              ? MeshDisplayState.HIDDEN
              : MeshDisplayState.VISIBLE;

          var prmAnimationReferenceHashes = prm.AnimationReferenceHashes;
          foreach (var hash in prmAnimationReferenceHashes) {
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

                var finBone = finBoneByHash[boneId];
                boneWeightList.Add(new BoneWeight(finBone, null, weight));
              }

              var boneWeights =
                  model.Skin.GetOrCreateBoneWeights(
                      VertexSpace.RELATIVE_TO_BONE,
                      boneWeightList.ToArray());
              finVertex.SetBoneWeights(boneWeights);
            }

            finVertices.Add(finVertex);
          }

          var finTriangleVertices = prm.Triangles
                                       .Select(vertexIndex =>
                                                   finVertices[
                                                       (int) vertexIndex])
                                       .ToArray();
          var triangles = mesh.AddTriangles(finTriangleVertices);
          triangles.SetMaterial(finMaterial);
        }
      }
    }

    // Adds animations
    {
      foreach (var animationDirectory in modelFileBundle.AnimationDirectories) {
        var binFile = animationDirectory.GetFilesWithFileType(".bin").Single();
        var animationResourceFile = new Resource(binFile);

        var mtn2Files = animationDirectory.GetFilesWithFileType(".mtn2").ToArray();
        if (mtn2Files.Any()) {
          foreach (var mtn2File in mtn2Files) {
            var mtn2 = new Mtn2();
            mtn2.Open(mtn2File);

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