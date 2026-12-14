using System.Drawing;
using System.IO.Compression;
using System.Numerics;
using fin.data.dictionaries;
using fin.data.lazy;
using fin.data.queues;
using fin.image;
using fin.image.io;
using fin.image.io.pixel;
using fin.image.io.tile;
using fin.image.util;
using fin.io;
using fin.math.transform;
using fin.model;
using fin.model.impl;
using fin.model.io;
using fin.model.io.importers;
using fin.model.util;
using fin.util.asserts;
using fin.util.sets;
using fin.util.streams;
using schema.binary;
using shockwave3d.api;

using SixLabors.ImageSharp.PixelFormats;

namespace shockwave3d.schema.w3d;

public sealed record W3dModelFileBundle(IReadOnlyTreeFile MainFile)
  : IModelFileBundle<W3dModelFileBundle, W3dModelImporter>;

public sealed class W3dModelImporter
  : IModelImporter<W3dModelImporter, W3dModelFileBundle> {
  public IModel Import(W3dModelFileBundle fileBundle) {
    var finModel = new ModelImpl {
      FileBundle = fileBundle,
      Files = fileBundle.MainFile.AsFileSet(),
    };

    var w3d = fileBundle.MainFile.ReadNew<W3d>(Endianness.LittleEndian);

    var blockDataDictionary = new BlockDataDictionary(w3d);

    var textureBlocksByName
        = blockDataDictionary.GetAllOfType<TextureDataBlockData>()
                             .ToListDictionary(b => b.Name);

    var texturesByName = new Dictionary<string, ITexture>();
    foreach (var (name, textureBlocks) in textureBlocksByName.GetPairs()) {
      IImage? image = null;

      {
        IImage? colorImage = null;
        IImage<L8>? grayscaleImage = null;

        foreach (var textureBlock in textureBlocks) {
          switch (textureBlock.ImageType) {
            case 1: {
              colorImage
                  = FinImage.FromStream(new MemoryStream(textureBlock.Bytes));
              break;
            }
            case 3: {
              using var br = new SchemaBinaryReader(textureBlock.Bytes,
                                                    Endianness.LittleEndian);
              var width = br.ReadInt32();
              var height = br.ReadInt32();
              var compressedSize = br.ReadUInt32();
              var compressedBytes = br.ReadBytes(compressedSize);

              var decompressedBytes = new ZLibStream(
                  new MemoryStream(compressedBytes),
                  CompressionMode.Decompress).ReadAllBytesWithoutKnowingLength();

              using var imageBr = new SchemaBinaryReader(decompressedBytes,
                Endianness.LittleEndian);
              grayscaleImage = PixelImageReader
                        .New(width,
                             height,
                             new UpsideDownPixelIndexer(
                                 new BasicPixelIndexer(width),
                                 height),
                             new L8PixelReader())
                        .ReadImage(imageBr);
              break;
            }
            default: break;
          }
        }

        if (colorImage != null && grayscaleImage != null) {
          Asserts.Equal((colorImage.Width, colorImage.Height),
                        (grayscaleImage.Width, grayscaleImage.Height));

          image = ChannelUtils.MergeColorAndAlphaImages(
              colorImage,
              grayscaleImage);

          colorImage.Dispose();
          grayscaleImage.Dispose();
        } else {
          image = colorImage ?? grayscaleImage;
        }
      }

      if (image != null) {
        var texture = finModel.MaterialManager.CreateTexture(image);
        texture.Name = name;
        texture.WrapModeU = texture.WrapModeV = WrapMode.REPEAT;
        texturesByName.TryAdd(name, texture);
      }
    }

    var lazyMaterials
        = new LazyDictionary<(string shaderName, bool isDecal),
            IReadOnlyMaterial?>(tuple => {
          var (shaderName, isDecal) = tuple;
          if (string.IsNullOrEmpty(shaderName)) {
            return null;
          }

          blockDataDictionary.TryToGetByNameAndType<ShaderBlockData>(
              shaderName,
              out var shaderBlock);

          IMaterial? material = null;
          if (shaderBlock?.TextureName != null &&
              texturesByName.TryGetValue(shaderBlock.TextureName,
                                         out var texture)) {
            material = finModel.MaterialManager.AddTextureMaterial(texture);
            material.IsDecal =
                isDecal ||
                texture.TransparencyType is not TransparencyType.OPAQUE;
          } else {
            string matName = shaderBlock?.MaterialName ?? shaderName;
            if (blockDataDictionary.TryToGetByNameAndType<MaterialBlockData>(
                    matName,
                    out var matBlock)) {
              material = finModel.MaterialManager.AddColorMaterial(
                  ToColor_(matBlock.DiffuseColor, matBlock.Opacity));
              material.IsDecal = isDecal;
            }
          }

          material?.Name = shaderName;
          return material;
        });

    var nodesByParent = blockDataDictionary.GetAllOfType<NodeBlockData>()
                                           .ToListDictionary(n => n.Parent);
    if (!nodesByParent.TryGetList("World", out var rootNodes)) {
      return finModel;
    }

    var rootBone = finModel.Skeleton.Root;
    rootBone.Transform.SetRotationDegrees(new Vector3(-90, 0, 0));

    var nodeQueue = new FinTuple2Queue<NodeBlockData, IBone>(
      rootNodes.Select(n => (n, rootBone)));
    while (nodeQueue.TryDequeue(out var nodeBlockData, out var parentFinBone)) {
      var finBone = parentFinBone.AddChild(nodeBlockData.Transform);
      finBone.Name = nodeBlockData.Name;

      var isHavokMesh =
          nodeBlockData.Name.Contains("havok",
                                      StringComparison.OrdinalIgnoreCase) ||
          nodeBlockData.MeshName.Contains("havok",
                                          StringComparison.OrdinalIgnoreCase);
      var isDecalMesh =
          nodeBlockData.Name.Contains("decal",
                                      StringComparison.OrdinalIgnoreCase) ||
          nodeBlockData.MeshName.Contains("decal",
                                          StringComparison.OrdinalIgnoreCase);

      if (!isHavokMesh &&
          !string.IsNullOrEmpty(nodeBlockData.MeshName) &&
          blockDataDictionary.TryToGetByNameAndType<MeshDeclarationBlockData>(
            nodeBlockData.MeshName,
            out var meshDeclarationBlockData)) {
        var meshBlocks = blockDataDictionary
                         .GetAllOfType<MeshBlockData>()
                         .Where(m => m.Name == nodeBlockData.MeshName)
                         .ToArray();
        if (meshBlocks.Length > 0) {
          blockDataDictionary.TryToGetByNameAndType<ModelBBlockData>(
            nodeBlockData.MeshName,
            out var continuationBlock);

          var w3dMesh = W3dBaseMeshDecoder.DecodeMesh(
            meshDeclarationBlockData,
            continuationBlock,
            meshBlocks,
            nodeBlockData.UnkName);

          var finSkin = finModel.Skin;

          var finMesh = finSkin.AddMesh();
          finMesh.Name = w3dMesh.Name;

          var boneWeights = finSkin.GetOrCreateBoneWeights(
            VertexSpace.RELATIVE_TO_BONE,
            finBone);

          var submeshMaterials
              = w3dMesh.Submeshes
                       .Select(subMesh => lazyMaterials[
                                   (subMesh.ShaderName, isDecalMesh)])
                       .ToArray();

          var verticesByKey
            = new Dictionary<(uint Pos, int Norm, int Uv0), IReadOnlyVertex>();
          IReadOnlyVertex GetOrAddFinVertex(W3dVertex v) {
            int uv0 = v.UvIndices.Length > 0 ? v.UvIndices[0] : -1;
            var key = (v.PositionIndex, v.NormalIndex, uv0);
            if (verticesByKey.TryGetValue(key, out var existing)) {
              return existing;
            }

            var finVertex = finSkin.AddVertex(
              w3dMesh.Positions[(int) v.PositionIndex]);
            finVertex.SetBoneWeights(boneWeights);

            if (v.NormalIndex != -1) {
              finVertex.SetLocalNormal(w3dMesh.Normals[v.NormalIndex]);
            }

            if (v.DiffuseColorIndex != -1) {
              finVertex.SetColor(w3dMesh.DiffuseColors[v.DiffuseColorIndex]);
            }

            for (int t = 0; t < v.UvIndices.Length; t++) {
              int uvIdx = v.UvIndices[t];
              if (uvIdx != -1) {
                var uv = w3dMesh.Uvs[uvIdx];
                // Convert Shockwave 3D bottom-up V to Fin/glTF top-down V.
                finVertex.SetUv(t, uv.X, 1.0f - uv.Y);
              }
            }

            verticesByKey[key] = finVertex;
            return finVertex;
          }

          foreach (var group in w3dMesh.Faces.GroupBy(f => f.ShadingId)) {
            var triangles = new List<(IReadOnlyVertex, IReadOnlyVertex, IReadOnlyVertex)>();
            foreach (var w3dFace in group) {
              var fv0 = GetOrAddFinVertex(w3dFace.Vertices[0]);
              var fv1 = GetOrAddFinVertex(w3dFace.Vertices[1]);
              var fv2 = GetOrAddFinVertex(w3dFace.Vertices[2]);
              triangles.Add((fv0, fv1, fv2));
            }

            var primitive = finMesh.AddTriangles(triangles);
            if (group.Key < submeshMaterials.Length &&
                submeshMaterials[group.Key] != null) {
              primitive.SetMaterial(submeshMaterials[group.Key]);
            }

            primitive.SetVertexOrder(VertexOrder.COUNTER_CLOCKWISE);
          }
        }
      }

      if (nodesByParent.TryGetList(nodeBlockData.Name, out var children)) {
        nodeQueue.Enqueue(children.Select(c => (c, bone: finBone)));
      }
    }

    return finModel;
  }

  private static Color ToColor_(Vector4 rgba, float opacity) {
    int a = Math.Clamp((int) MathF.Round(rgba.W * opacity * 255f), 0, 255);
    int r = Math.Clamp((int) MathF.Round(rgba.X * 255f), 0, 255);
    int g = Math.Clamp((int) MathF.Round(rgba.Y * 255f), 0, 255);
    int b = Math.Clamp((int) MathF.Round(rgba.Z * 255f), 0, 255);
    return Color.FromArgb(a, r, g, b);
  }
}
