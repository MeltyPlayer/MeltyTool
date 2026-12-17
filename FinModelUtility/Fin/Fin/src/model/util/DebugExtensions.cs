using System.Drawing;
using System.Linq;
using System.Numerics;

namespace fin.model.util;

public static class DebugExtensions {
  public static void AddDebugNormals(this IModel model) {
    var scale = 200;

    var skin = model.Skin;

    var vertices = skin.Vertices.ToArray();
    var lineVertices =
        vertices.Where(v => v.TryGetLocalNormal(out _))
                .Select(v => {
                  var localNormal = v.TryGetLocalNormal(out var normal)
                      ? normal
                      : Vector3.Zero;

                  var toVertex
                      = skin.AddVertex(v.LocalPosition +
                                       scale * localNormal);
                  toVertex.SetBoneWeights(v.BoneWeights!);
                  return ((IReadOnlyVertex) v, (IReadOnlyVertex) toVertex);
                });

    skin.AddMesh()
        .AddLines(lineVertices.ToArray())
        .SetMaterial(model.MaterialManager.AddColorMaterial(Color.Cyan));
  }
}