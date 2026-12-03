using System.IO;
using System.IO.Compression;
using System.Linq;
using fin.data.dictionaries;
using fin.data.queues;
using fin.image;
using fin.image.io;
using fin.image.io.pixel;
using fin.image.io.tile;
using fin.io;
using fin.model;
using fin.model.impl;
using fin.model.io;
using fin.model.io.importers;
using fin.model.util;
using fin.util.sets;
using fin.util.streams;
using schema.binary;
using shockwave3d.api;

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

    foreach (var textureDataBlockData in blockDataDictionary
               .GetAllOfType<TextureDataBlockData>()) {
      ITexture? texture = null;
      switch (textureDataBlockData.ImageType) {
        case 1: {
          var img = FinImage.FromStream(
            new MemoryStream(textureDataBlockData.Bytes));
          texture = finModel.MaterialManager.CreateTexture(img);
          break;
        }
        case 3: {
          using var br = new SchemaBinaryReader(textureDataBlockData.Bytes,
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
          var img = PixelImageReader
                    .New(width,
                         height,
                         new UpsideDownPixelIndexer(
                           new BasicPixelIndexer(width),
                           height),
                         new L8PixelReader())
                    .ReadImage(imageBr);
          texture = finModel.MaterialManager.CreateTexture(img);
          break;
        }
        default: break;
      }

      texture?.Name = textureDataBlockData.Name;
    }

    var nodesByParent = blockDataDictionary.GetAllOfType<NodeBlockData>()
                                           .ToListDictionary(n => n.Parent);
    var nodeQueue = new FinTuple2Queue<NodeBlockData, IBone>(
      nodesByParent["World"].Select(n => (n, finModel.Skeleton.Root)));
    while (nodeQueue.TryDequeue(out var nodeBlockData, out var parentFinBone)) {
      var finBone = parentFinBone.AddChild(nodeBlockData.Transform);
      finBone.Name = nodeBlockData.Name;

      if (blockDataDictionary.TryToGetByNameAndType<MeshDeclarationBlockData>(
            nodeBlockData.MeshName,
            out var meshDeclarationBlockData) &&
          blockDataDictionary.TryToGetByNameAndType<MeshBlockData>(
            nodeBlockData.MeshName,
            out var meshBlockData)) {
        var w3dMesh = W3dBaseMeshDecoder.DecodeMesh(meshDeclarationBlockData,
                                                    meshBlockData);

        var finSkin = finModel.Skin;

        var finMesh = finSkin.AddMesh();
        finMesh.Name = meshBlockData.Name;

        var boneWeights
          = finSkin.GetOrCreateBoneWeights(
            VertexSpace.RELATIVE_TO_BONE,
            finBone);

        foreach (var w3dFace in w3dMesh.Faces) {
          var finVertices = w3dFace.Vertices.Select(v => {
            var finVertex
              = finSkin.AddVertex(w3dMesh.Positions[(int) v.PositionIndex]);

            if (v.NormalIndex != -1) {
              finVertex.SetLocalNormal(w3dMesh.Normals[v.NormalIndex]);
            }

            if (v.DiffuseColorIndex != -1) {
              finVertex.SetColor(w3dMesh.DiffuseColors[v.DiffuseColorIndex]);
            }

            // TODO: Support specular color by having 2 colors per vertex

            return finVertex;
          }).ToArray();
        }
      }

      if (nodesByParent.TryGetList(nodeBlockData.Name, out var children)) {
        nodeQueue.Enqueue(children.Select(c => (c, bone: finBone)));
      }
    }

    return finModel;
  }
}