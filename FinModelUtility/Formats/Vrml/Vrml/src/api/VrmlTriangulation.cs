using System.Numerics;
using System.Runtime.CompilerServices;

using fin.color;
using fin.data.dictionaries;
using fin.math;
using fin.math.geometry;
using fin.math.matrix.three;
using fin.model;
using fin.util.asserts;

using LibTessDotNet;

namespace vrml.api;

public static class VrmlTriangulation {
  public static IPrimitive? AddNgon(
      this IMesh finMesh,
      ISkin<INormalVertex> finSkin,
      IReadOnlyList<INormalVertex> finVertices,
      VertexOrder vertexOrdering) {
    if (finVertices.Count < 3) {
      return null;
    }

    var hasNormal = finVertices.Any(v => v.LocalNormal != null);

    IPrimitive finPrimitive;
    if (finVertices.Count == 3) {
      if (!hasNormal) {
        AddFaceNormal_(finVertices, vertexOrdering);
      }

      finPrimitive = finMesh.AddTriangles(finVertices);
    } else if (finVertices.Count == 4) {
      if (!hasNormal) {
        AddFaceNormal_(finVertices, vertexOrdering);
      }

      finPrimitive = finMesh.AddQuads(finVertices);
    } else {
      var triangulatedVertices = TriangulateVertices_(finSkin, finVertices);
      if (!hasNormal) {
        AddFaceNormal_(triangulatedVertices, vertexOrdering);
      }

      finPrimitive = finMesh.AddTriangles(triangulatedVertices);
    }

    finPrimitive.SetVertexOrder(vertexOrdering);

    return finPrimitive;
  }

  private static INormalVertex[] TriangulateVertices_(
      ISkin<INormalVertex> skin,
      IReadOnlyList<INormalVertex> finVertices) {
    var mergedVertices = new List<ContourVertex>();
    {
      INormalVertex? previousVertex = null;
      foreach (var finVertex in finVertices) {
        if (previousVertex != null &&
            finVertex.LocalPosition.IsRoughly(previousVertex.LocalPosition)) {
          continue;
        }

        var p = finVertex.LocalPosition;
        mergedVertices.Add(new ContourVertex(new Vec3(p.X, p.Y, p.Z),
                                             finVertex));
        previousVertex = finVertex;
      }
    }

    CombineCallback combineVertices = (position, otherVertexData, weights) => {
      var otherVertices = otherVertexData.Cast<INormalVertex>().ToArray();
      var finVertex = skin.AddVertex(otherVertices.Average((v, i) => v.LocalPosition * weights[i]));

      {
        if (otherVertices.Any(v => v.BoneWeights != null)) {
          var vertexSpace = otherVertices.Where(v => v.BoneWeights != null)
                                         .Select(v => v.BoneWeights.VertexSpace)
                                         .First();
          var weightByBone = new NumberDictionary<IReadOnlyBone, float>();

          for (var i = 0; i < otherVertices.Length; ++i) {
            var otherVertex = otherVertices[i];
            foreach (var boneWeight in otherVertex.BoneWeights?.Weights ?? []) {
              weightByBone[boneWeight.Bone] += boneWeight.Weight * weights[i];
            }
          }

          finVertex.SetBoneWeights(
              skin.GetOrCreateBoneWeights(
                  vertexSpace,
                  weightByBone.Select(t => new BoneWeight(
                                          t.Key,
                                          null,
                                          t.Value))
                              .ToArray()));
        }
      }

      if (finVertex is ISingleColorVertex singleColorVertex) {
        var otherSingleColorVertices = otherVertices.Cast<ISingleColorVertex>();
        if (otherSingleColorVertices.Any(v => v.GetColor() != null)) {
          singleColorVertex
              .SetColor(otherSingleColorVertices
                            .Average((v, i) => (v.GetColor()?.AsVector4() ??
                                                Vector4.Zero) * weights[i]));
        }
      } else if (finVertex is IMultiColorVertex multiColorVertex) {
        var otherMultiColorVertices = otherVertices.Cast<IMultiColorVertex>();
        var colorCount = otherMultiColorVertices.Max(v => v.ColorCount);
        for (var i = 0; i < colorCount; ++i) {
          if (otherMultiColorVertices.Any(v => v.GetColor(i) != null)) {
            multiColorVertex
                .SetColor(
                    i,
                    otherMultiColorVertices
                        .Average((v, i) => (v.GetColor(i)?.AsVector4() ??
                                      Vector4.Zero) * weights[i]));
          }
        }
      }

      if (finVertex is ISingleUvVertex singleUvVertex) {
        var otherSingleUvVertices = otherVertices.Cast<ISingleUvVertex>();
        if (otherSingleUvVertices.Any(v => v.GetUv() != null)) {
          singleUvVertex
              .SetUv(otherSingleUvVertices
                         .Average((v, i) => (v.GetUv() ?? Vector2.Zero) * weights[i]));
        }
      } else if (finVertex is IMultiUvVertex multiUvVertex) {
        var otherMultiUvVertices = otherVertices.Cast<IMultiUvVertex>();
        var uvCount = otherMultiUvVertices.Max(v => v.UvCount);
        for (var i = 0; i < uvCount; ++i) {
          if (otherMultiUvVertices.Any(v => v.GetUv(i) != null)) {
            multiUvVertex
                .SetUv(
                    i,
                    otherMultiUvVertices
                        .Average((v, i) => (v.GetUv(i) ?? Vector2.Zero) * weights[i]));
          }
        }
      }

      return finVertex;
    };

    var tess = new Tess();
    tess.AddContour(mergedVertices.ToArray());
    tess.Tessellate(combineCallback: combineVertices);

    var allVertices = tess.Vertices
                          .Select(v => v.Data.AssertAsA<INormalVertex>())
                          .ToArray();
    foreach (var finVertex in allVertices) {
      finVertex.SetLocalNormal(tess.Normal.X, tess.Normal.Y, tess.Normal.Z);
    }

    return tess.Elements.Select(e => allVertices[e]).ToArray();
  }

  private static void AddFaceNormal_(IReadOnlyList<INormalVertex> vertices,
                                     VertexOrder vertexOrder) {
    var a = vertices[0].LocalPosition;
    var b = vertices[1].LocalPosition;
    var c = vertices[2].LocalPosition;

    var normal = TriangleUtil.CalculateNormal(a, b, c);
    if (vertexOrder == VertexOrder.CLOCKWISE) {
      normal *= -1;
    }

    foreach (var vertex in vertices) {
      vertex.SetLocalNormal(normal);
    }
  }
}