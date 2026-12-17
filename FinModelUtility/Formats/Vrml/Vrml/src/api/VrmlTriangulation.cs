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
      ISkin finSkin,
      IReadOnlyList<IVertex> finVertices,
      VertexOrder vertexOrdering) {
    if (finVertices.Count < 3) {
      return null;
    }

    var hasNormal = finVertices.Any(v => v.TryGetLocalNormal(out _));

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

  private static IVertex[] TriangulateVertices_(
      ISkin skin,
      IReadOnlyList<IVertex> finVertices) {
    var mergedVertices = new List<ContourVertex>();
    {
      IVertex? previousVertex = null;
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
      var otherVertices = otherVertexData.Cast<IVertex>().ToArray();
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

      var colorCount = otherVertices.Max(v => v.ColorCount);
      for (var c = 0; c < colorCount; ++c) {
        if (otherVertices.Any(v => v.GetColor(c) != null)) {
          finVertex.SetColor(
              c,
              otherVertices.Average(
                  (v, w) => (v.GetColor(c)?.AsVector4() ?? Vector4.Zero) *
                            weights[w]));
        }
      }

      var uvCount = otherVertices.Max(v => v.UvCount);
      for (var u = 0; u < uvCount; ++u) {
        if (otherVertices.Any(v => v.GetUv(u) != null)) {
          finVertex.SetUv(
              u,
              otherVertices.Average(
                  (v, w) => (v.GetUv(u) ?? Vector2.Zero) * weights[w]));
        }
      }

      return finVertex;
    };

    var tess = new Tess();
    tess.AddContour(mergedVertices.ToArray());
    tess.Tessellate(combineCallback: combineVertices);

    var allVertices = tess.Vertices
                          .Select(v => v.Data.AssertAsA<IVertex>())
                          .ToArray();
    foreach (var finVertex in allVertices) {
      finVertex.SetLocalNormal(tess.Normal.X, tess.Normal.Y, tess.Normal.Z);
    }

    return tess.Elements.Select(e => allVertices[e]).ToArray();
  }

  private static void AddFaceNormal_(IReadOnlyList<IVertex> vertices,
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