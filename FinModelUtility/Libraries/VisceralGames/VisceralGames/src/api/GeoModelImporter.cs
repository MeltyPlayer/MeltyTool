using fin.data.dictionaries;
using fin.data.lazy;
using fin.data.queues;
using fin.io;
using fin.math.matrix.four;
using fin.model;
using fin.model.impl;
using fin.model.io.importers;
using fin.model.util;
using fin.util.enumerables;
using fin.util.hash;

using visceral.schema.geo;
using visceral.schema.mtlb;
using visceral.schema.rcb;

using Matrix4x4 = System.Numerics.Matrix4x4;

namespace visceral.api;

public sealed class GeoModelImporter : IModelImporter<GeoModelImporter, GeoModelFileBundle> {
  public const bool STRICT_DAT = false;

  public IModel Import(GeoModelFileBundle modelFileBundle) {
    var files = modelFileBundle.Files.ToHashSet();
    var finModel = new ModelImpl {
        FileBundle = modelFileBundle,
        Files = files,
    };

    // Builds skeletons
    IBone[] finBones = [];
    var rcbFile = modelFileBundle.RcbFile;
    if (rcbFile != null) {
      var rcb = rcbFile.ReadNew<Rcb>();
      this.AddRcbFileToModel_(finModel, rcb, out finBones);

      var bnkFileIdsDictionary = modelFileBundle.BnkFileIdsDictionary;
      var bnkFiles
          = rcb.MainBnkId.Yield()
               .Concat(rcb.Skeletons.Select(s => s.BnkId))
               .Distinct()
               .SelectMany(
                   id => bnkFileIdsDictionary.TryToLookUpBnks(id, out var bnks)
                       ? bnks
                       : [])
               .DistinctBy(f => f.FullPath, StringComparer.OrdinalIgnoreCase)
               .OrderBy(GetBnkPriority_);

      foreach (var bnkFile in bnkFiles) {
        files.Add(bnkFile);
        new BnkReader().ReadBnk(finModel, bnkFile, rcbFile, finBones);
      }
    }

    // Gets materials
    var mtlbFileIdsDictionary = modelFileBundle.MtlbFileIdsDictionary;
    var tg4hFileIdDictionary = modelFileBundle.Tg4hFileIdDictionary;

    var tg4ImageReader = new Tg4ImageReader();
    var lazyTextureByBundleDictionary
        = new LazyDictionary<Tg4ImageFileBundle, ITexture>(
            bundle => {
              var image = tg4ImageReader.ReadImage(bundle);
              var finTexture = finModel.MaterialManager.CreateTexture(image);
              finTexture.Name = bundle.Tg4hFile.NameWithoutExtension.ToString();

              // TODO: How is this set??
              finTexture.WrapModeU = WrapMode.REPEAT;
              finTexture.WrapModeV = WrapMode.REPEAT;

              return finTexture;
            });
    var lazyTextureByIdDictionary = new LazyDictionary<uint, ITexture>(
        id => {
          var tg4hFile = tg4hFileIdDictionary[id];
          var tg4dFile
              = new FinFile(tg4hFile.FullNameWithoutExtension + ".tg4d");
          files.Add(tg4hFile);
          files.Add(tg4dFile);

          return lazyTextureByBundleDictionary[new Tg4ImageFileBundle {
              Tg4hFile = tg4hFile,
              Tg4dFile = tg4dFile,
          }];
        });
    var lazyTextureByChannelDictionary
        = new LazyDictionary<MtlbChannel?, ITexture?>(
            channel => {
              if (channel?.TextureId is not { } textureId) {
                return null;
              }

              return lazyTextureByIdDictionary[textureId];
              //return lazyTextureByPathDictionary[channel.Path];
            });
    var lazyMtlbDictionary = new LazyDictionary<uint, IReadOnlyList<Mtlb>>(
        mtlbId =>
            mtlbFileIdsDictionary[mtlbId]
                .Select(mtlbFile => mtlbFile.ReadNew<Mtlb>())
                .ToArray());
    var lazyMaterialDictionary = new LazyDictionary<uint, IMaterial>(
        mtlbId => {
          var mtlb = lazyMtlbDictionary[mtlbId].First();

          var samplerChannels =
              mtlb.HighLodMaterialChannels
                  .Where(c => c.MtlbChannelCategory ==
                              MtlbChannelCategory.Sampler)
                  .Where(c => c.Path != "(null)" && c.Path.Contains('.'))
                  .DistinctBy(c => FluentHash.Start()
                                             .With(c.Type)
                                             .With(c.Path))
                  .ToArray();

          var material
              = finModel.MaterialManager.AddStandardMaterial();
          material.DiffuseTexture = lazyTextureByChannelDictionary[
              samplerChannels.FirstOrDefault(
                  channel => channel.Type ==
                             MtlbChannelType.DiffuseSampler)];
          material.NormalTexture = lazyTextureByChannelDictionary[
              samplerChannels.FirstOrDefault(
                  channel => channel.Type ==
                             MtlbChannelType.NormalSampler)];
          material.AmbientOcclusionTexture = lazyTextureByChannelDictionary[
              samplerChannels.FirstOrDefault(
                  channel => channel.Type ==
                             MtlbChannelType.OcclusionSampler)];
          material.SpecularTexture = lazyTextureByChannelDictionary[
              samplerChannels.FirstOrDefault(
                  channel => channel.Type ==
                             MtlbChannelType.SpecularTexSampler)];
          material.EmissiveTexture = lazyTextureByChannelDictionary[
              samplerChannels.FirstOrDefault(
                  channel => channel.Type ==
                             MtlbChannelType.EmissiveSampler)];

          material.Name = mtlb.Name;

          return material;
        });

    // Builds meshes
    var geoFiles = modelFileBundle.GeoFiles;
    foreach (var geoFile in geoFiles) {
      this.AddGeoFileToModel_(finModel,
                              geoFile,
                              finBones,
                              lazyMaterialDictionary);
    }

    return finModel;
  }

  private void AddRcbFileToModel_(IModel finModel,
                                  Rcb rcb,
                                  out IBone[] finBones) {
    finBones = [];

    foreach (var rcbSkeleton in rcb.Skeletons) {
      finBones = new IBone[rcbSkeleton.Bones.Count];

      var finRoot = finModel.Skeleton.Root.AddRoot(0, 0, 0);
      finRoot.Name = rcbSkeleton.SkeletonName;

      var rootChildren = new List<int>();
      var childIndices = new ListDictionary<int, int>();
      for (var i = 0; i < rcbSkeleton.BoneParentIdMap.Count; ++i) {
        var parent = rcbSkeleton.BoneParentIdMap[i];
        if (parent == -1) {
          rootChildren.Add(i);
        } else {
          childIndices.Add(parent, i);
        }
      }

      var boneQueue =
          new FinTuple2Queue<IBone, int>(
              rootChildren.Select(id => (finRoot, id)));
      while (boneQueue.TryDequeue(out var finParentBone, out var id)) {
        var parentId = rcbSkeleton.BoneParentIdMap[id];
        var rcbBone = rcbSkeleton.Bones[id];

        var currentMatrix = this.GetMatrixFromBone_(rcbBone.Matrix);
        if (parentId != -1) {
          var rcbParentBone = rcbSkeleton.Bones[parentId];
          var parentMatrix = this.GetMatrixFromBone_(rcbParentBone.Matrix);
          currentMatrix *= parentMatrix.AssertInvert();
        }

        var finBone = finParentBone.AddChild(currentMatrix);
        finBones[id] = finBone;

        if (childIndices.TryGetList(id, out var currentChildren)) {
          boneQueue.Enqueue(
              currentChildren!.Select(childId => (finBone, childId)));
        }
      }
    }
  }

  private void AddGeoFileToModel_(
      ModelImpl finModel,
      IReadOnlyTreeFile geoFile,
      IBone[] finBones,
      IReadOnlyFinDictionary<uint, IMaterial> materialDictionary) {
    var geo = geoFile.ReadNew<Geo>();

    foreach (var geoBone in geo.Bones) {
      if (geoBone.Id < finBones.Length) {
        finBones[geoBone.Id].Name = geoBone.Name;
      }
    }

    var finSkin = finModel.Skin;
    foreach (var geoMesh in geo.Meshes) {
      var finMesh = finSkin.AddMesh();
      finMesh.Name = geoMesh.Name;

      var finMaterial = materialDictionary[geoMesh.MtlbId];

      var hasVertexAlpha =
          geoMesh.Vertices.Any(v => v.Color is uint c && (c >> 24) < 0xFF);

      var finVertices =
          geoMesh
              .Vertices
              .Select(
                  geoVertex => {
                    var vertex = finSkin.AddVertex(geoVertex.Position);

                    var boneWeights =
                        geoVertex.Bones.Count > 0 && finBones.Length > 0
                            ? geoVertex.Weights
                                       .Select((weight, i)
                                                   => (geoVertex.Bones[i],
                                                       weight))
                                       .Where(boneWeight
                                                  => boneWeight.weight > 0)
                                       .Select(boneWeight
                                                   => new BoneWeight(
                                                       finBones[
                                                           geo.Bones[
                                                                   boneWeight
                                                                       .Item1]
                                                               .Id],
                                                       null,
                                                       boneWeight.Item2))
                                       .ToArray()
                            : [];

                    if (boneWeights.Length > 0) {
                      vertex.SetBoneWeights(
                          finSkin.GetOrCreateBoneWeights(
                              VertexSpace.RELATIVE_TO_WORLD,
                              boneWeights));
                    }

                    vertex.SetLocalNormal(geoVertex.Normal);
                    vertex.SetLocalTangent(geoVertex.Tangent);
                    vertex.SetUv(0, geoVertex.Uv);
                    if (geoVertex.Uv2 is { } uv2) {
                      vertex.SetUv(1, uv2);
                    }
                    if (hasVertexAlpha && geoVertex.Color is uint color) {
                      // D3DCOLOR is ARGB; Dead Space shaders only sample COLOR0.w (m_vertAlpha).
                      var alpha = (byte) (color >> 24);
                      vertex.SetColorBytes(byte.MaxValue,
                                           byte.MaxValue,
                                           byte.MaxValue,
                                           alpha);
                    }

                    return vertex as IReadOnlyVertex;
                  })
              .ToArray();

      var triangles = geoMesh.Faces.Select(geoFace => {
                               var indices = geoFace.Indices
                                                    .Select(
                                                        index => index -
                                                            geoMesh
                                                                .BaseVertexIndex)
                                                    .ToArray();
                               return (finVertices[indices[0]],
                                       finVertices[indices[1]],
                                       finVertices[indices[2]]);
                             })
                             .ToArray();

      finMesh.AddTriangles(triangles)
             .SetMaterial(finMaterial)
             .SetVertexOrder(VertexOrder.COUNTER_CLOCKWISE);
    }
  }

  public Matrix4x4 GetMatrixFromBone_(in Matrix4x4 matrix)
    => matrix.AssertInvert();

  private static int GetBnkPriority_(IReadOnlyTreeFile bnkFile) {
    var fullPath = bnkFile.FullPath;
    if (fullPath.Contains(@"\se\", StringComparison.OrdinalIgnoreCase) ||
        fullPath.Contains("/se/", StringComparison.OrdinalIgnoreCase)) {
      return 2;
    }

    var name = bnkFile.NameWithoutExtension;
    if (name.Contains("_se_", StringComparison.OrdinalIgnoreCase) ||
        name.StartsWith("se_", StringComparison.OrdinalIgnoreCase)) {
      return 2;
    }

    if (name.Contains("coremot", StringComparison.OrdinalIgnoreCase) ||
        name.Contains("coremove", StringComparison.OrdinalIgnoreCase)) {
      return 0;
    }

    return 1;
  }
}