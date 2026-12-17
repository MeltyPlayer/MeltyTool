using System;
using System.Linq;
using System.Numerics;

using fin.data.indexable;
using fin.model.skeleton;

using SharpGLTF.Geometry;
using SharpGLTF.Geometry.VertexTypes;

namespace fin.model.io.exporters.gltf;

public sealed class GltfVertexBuilder {
  public bool UvIndices { get; set; }

  private static readonly (int, float)[] defaultSkinning_ = [(0, 1)];

  private readonly SparseIndexableDictionary<IReadOnlyBoneWeights, (int, float)[]>
      skinningByBoneWeights_ = new();

  public GltfVertexBuilder(IReadOnlyModel model) {
    foreach (var boneWeights in model.Skin.BoneWeights) {
      this.skinningByBoneWeights_[boneWeights] =
          boneWeights.Weights.Select(boneWeight => (
                                         boneWeight.Bone.Index,
                                         boneWeight.Weight))
                     .ToArray();
    }
  }

  public IVertexBuilder CreateVertexBuilder(
      IReadOnlyBoneTransformManager boneTransformManager,
      IReadOnlyVertex vertex,
      float scale,
      bool hasNormals,
      bool hasTangents,
      int colorCount,
      int uvCount,
      int weightCount) {
    var geometryType
        = GltfBuilderUtil.GetGeometryType(hasNormals, hasTangents);
    var materialType = !this.UvIndices
        ? GltfBuilderUtil.GetMaterialType(colorCount, uvCount)
        : typeof(VertexTexture1);
    var skinningType = GltfBuilderUtil.GetSkinningType(weightCount);

    var vertexBuilderType
        = typeof(VertexBuilder<,,>).MakeGenericType(
            [geometryType, materialType, skinningType]);

    var vertexBuilder
        = (IVertexBuilder) Activator.CreateInstance(vertexBuilderType);

    // Geo
    {
      boneTransformManager.ProjectVertexPositionNormalTangent(
          vertex,
          out var outPosition,
          out var outNormal,
          out var outTangent);

      var position =
          new Vector3(outPosition.X * scale,
                      outPosition.Y * scale,
                      outPosition.Z * scale);

      if (!hasNormals) {
        vertexBuilder.SetGeometry(new VertexPosition(position));
      } else {
        var normal = Vector3.Normalize(outNormal);

        if (!hasTangents) {
          vertexBuilder.SetGeometry(
              new VertexPositionNormal(position, normal));
        } else {
          var tangent = Vector4.Normalize(outTangent);
          vertexBuilder.SetGeometry(
              new VertexPositionNormalTangent(
                  position,
                  normal,
                  tangent));
        }
      }
    }

    // Material
    if (!this.UvIndices) {
      vertexBuilder.SetMaterial(
          GetVertexMaterial_(vertex, colorCount, uvCount));
    } else {
      var index = vertex.Index;

      vertexBuilder.SetMaterial(
          new VertexTexture1(new Vector2(uvCount > 0 ? index : -1,
                                         colorCount > 0 ? index : -1)));
    }

    // Skinning
    {
      var boneWeights = vertex.BoneWeights;
      var skinningArray = boneWeights == null
          ? defaultSkinning_
          : this.skinningByBoneWeights_[boneWeights];

      IVertexSkinning skinning = weightCount switch {
          > 4 => new VertexJoints8(skinningArray),
          > 0 => new VertexJoints4(skinningArray),
          _   => new VertexEmpty()
      };

      vertexBuilder.SetSkinning(skinning);
    }

    return vertexBuilder;
  }

  private static IVertexMaterial GetVertexMaterial_(
      IReadOnlyVertex vertex,
      int colorCount,
      int uvCount)
    => colorCount switch {
        >= 2 => uvCount switch {
            >= 4 => new VertexColor2Texture4(
                vertex.GetColorOrDefault(0),
                vertex.GetColorOrDefault(1),
                vertex.GetUvOrDefault(0),
                vertex.GetUvOrDefault(1),
                vertex.GetUvOrDefault(2),
                vertex.GetUvOrDefault(3)),
            3 => new VertexColor2Texture3(
                vertex.GetColorOrDefault(0),
                vertex.GetColorOrDefault(1),
                vertex.GetUvOrDefault(0),
                vertex.GetUvOrDefault(1),
                vertex.GetUvOrDefault(2)),
            2 => new VertexColor2Texture2(
                vertex.GetColorOrDefault(0),
                vertex.GetColorOrDefault(1),
                vertex.GetUvOrDefault(0),
                vertex.GetUvOrDefault(1)),
            1 => new VertexColor2Texture1(
                vertex.GetColorOrDefault(0),
                vertex.GetColorOrDefault(1),
                vertex.GetUvOrDefault(0)),
            _ => new VertexColor2(
                vertex.GetColorOrDefault(0),
                vertex.GetColorOrDefault(1))
        },
        1 => uvCount switch {
            >= 4 => new VertexColor1Texture4(
                vertex.GetColorOrDefault(0),
                vertex.GetUvOrDefault(0),
                vertex.GetUvOrDefault(1),
                vertex.GetUvOrDefault(2),
                vertex.GetUvOrDefault(3)),
            3 => new VertexColor1Texture3(
                vertex.GetColorOrDefault(0),
                vertex.GetUvOrDefault(0),
                vertex.GetUvOrDefault(1),
                vertex.GetUvOrDefault(2)),
            2 => new VertexColor1Texture2(
                vertex.GetColorOrDefault(0),
                vertex.GetUvOrDefault(0),
                vertex.GetUvOrDefault(1)),
            1 => new VertexColor1Texture1(
                vertex.GetColorOrDefault(0),
                vertex.GetUvOrDefault(0)),
            _ => new VertexColor1(
                vertex.GetColorOrDefault(0))
        },
        _ => uvCount switch {
            >= 4 => new VertexTexture4(
                vertex.GetUvOrDefault(0),
                vertex.GetUvOrDefault(1),
                vertex.GetUvOrDefault(2),
                vertex.GetUvOrDefault(3)),
            3 => new VertexTexture3(
                vertex.GetUvOrDefault(0),
                vertex.GetUvOrDefault(1),
                vertex.GetUvOrDefault(2)),
            2 => new VertexTexture2(
                vertex.GetUvOrDefault(0),
                vertex.GetUvOrDefault(1)),
            1 => new VertexTexture1(
                vertex.GetUvOrDefault(0)),
            _ => new VertexEmpty()
        },
    };
}

public static class VertexExtensions {
  extension(IReadOnlyVertex vertex) {
    public Vector4 GetColorOrDefault(int index) {
      var color = vertex.GetColor(index);
      return new(color?.Rf ?? 1, color?.Gf ?? 1, color?.Bf ?? 1, color?.Af ?? 1);
    }

    public Vector2 GetUvOrDefault(int index)
      => vertex.GetUv(index) ?? Vector2.Zero;
  }
}