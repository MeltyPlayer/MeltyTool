using System.Collections.Generic;
using System.Drawing;
using System.Numerics;

using fin.color;
using fin.data.lists;
using fin.math.xyz;

namespace fin.model.impl;

public partial class ModelImpl {
  private partial class SkinImpl {
    private readonly VertexSoaImpl soa_;
    private readonly List<IVertex> vertices_;
    public IReadOnlyVertexSoa VertexSoa => this.soa_;
    public IReadOnlyList<IVertex> Vertices => this.vertices_;

    public IVertex AddVertex(in Vector3 position) {
      var vertex = new VertexImpl(this.soa_, this.vertices_.Count);
      this.soa_.LocalPositions.Add(position);
      this.vertices_.Add(vertex);
      return vertex;
    }

    private sealed class VertexSoaImpl(int initialVertexCount)
        : IReadOnlyVertexSoa {
      public List<Vector3> LocalPositions { get; } = new(initialVertexCount);
      public SparseList<Vector3>? LocalNormals { get; set; }
      public SparseList<Vector4>? LocalTangents { get; set; }
      public SparseList<IColor>?[]? Colors { get; set; }
      public SparseList<Vector2>?[]? Uvs { get; set; }
      public SparseList<IReadOnlyBoneWeights>? BoneWeights { get; set; }

      IReadOnlyList<Vector3> IReadOnlyVertexSoa.LocalPositions
        => this.LocalPositions;
      IReadOnlySparseList<Vector3>? IReadOnlyVertexSoa.LocalNormals
        => this.LocalNormals;
      IReadOnlySparseList<Vector4>? IReadOnlyVertexSoa.LocalTangents
        => this.LocalTangents;
      IReadOnlyList<IReadOnlySparseList<IColor>?>? IReadOnlyVertexSoa.Colors
        => this.Colors;
      IReadOnlyList<IReadOnlySparseList<Vector2>?>? IReadOnlyVertexSoa.Uvs
        => this.Uvs;
      IReadOnlySparseList<IReadOnlyBoneWeights>? IReadOnlyVertexSoa.BoneWeights
        => this.BoneWeights;
    }

    private sealed class VertexImpl(VertexSoaImpl soa, int index) : IVertex {
      public int Index => index;


      public Vector3 LocalPosition => soa.LocalPositions[index];

      public void SetLocalPosition(IReadOnlyXyz localPosition)
        => this.SetLocalPosition(new Vector3(localPosition.X,
                                             localPosition.Y,
                                             localPosition.Z));

      public void SetLocalPosition(float x, float y, float z)
        => this.SetLocalPosition(new Vector3(x, y, z));

      public void SetLocalPosition(in Vector3 localPosition)
        => soa.LocalPositions[index] = localPosition;


      public bool TryGetLocalNormal(out Vector3 localNormal) {
        if (soa.LocalNormals?.TryGetValue(index, out localNormal) == true) {
          return true;
        }

        localNormal = default;
        return false;
      }

      public void SetLocalNormal(IReadOnlyXyz localNormal)
        => this.SetLocalNormal(new Vector3(localNormal.X,
                                           localNormal.Y,
                                           localNormal.Z));

      public void SetLocalNormal(float x, float y, float z)
        => this.SetLocalNormal(new Vector3(x, y, z));

      public void SetLocalNormal(Vector3 localNormal) {
        soa.LocalNormals ??= new(soa.LocalPositions.Count);
        soa.LocalNormals[index] = localNormal;
      }

      public void ClearLocalNormal() => soa.LocalNormals?.Remove(index);

      public bool TryGetLocalTangent(out Vector4 localTangent) {
        if (soa.LocalTangents?.TryGetValue(index, out localTangent) == true) {
          return true;
        }

        localTangent = default;
        return false;
      }

      public void SetLocalTangent(IReadOnlyVector4 localTangent)
        => this.SetLocalTangent(new Vector4(localTangent.X,
                                            localTangent.Y,
                                            localTangent.Z,
                                            localTangent.W));

      public void SetLocalTangent(float x, float y, float z, float w)
        => this.SetLocalTangent(new Vector4(x, y, z, w));

      public void SetLocalTangent(Vector4 localTangent) {
        soa.LocalTangents ??= new(soa.LocalPositions.Count);
        soa.LocalTangents[index] = localTangent;
      }


      public void SetColor(Color? color)
        => this.SetColor(color != null
                             ? FinColor.FromSystemColor(color.Value)
                             : null);

      public void SetColor(IColor? color)
        => this.SetColorImpl_(0, color);

      public void SetColor(Vector4? color)
        => this.SetColor(color != null
                             ? FinColor.FromRgbaFloats(
                                 color.Value.X,
                                 color.Value.Y,
                                 color.Value.Z,
                                 color.Value.W)
                             : null);

      public void SetColor(IReadOnlyVector4? color)
        => this.SetColor(color != null
                             ? FinColor.FromRgbaFloats(
                                 color.X,
                                 color.Y,
                                 color.Z,
                                 color.W)
                             : null);

      public void SetColor(int colorIndex, Color? color)
        => this.SetColor(colorIndex,
                         color != null
                             ? FinColor.FromSystemColor(color.Value)
                             : null);

      public void SetColor(int colorIndex, IColor? color)
        => this.SetColorImpl_(colorIndex, color);

      private void SetColorImpl_(int colorIndex, IColor? color) {
        if (color == null) {
          if (soa.Colors != null &&
              (uint) colorIndex < (uint) soa.Colors.Length) {
            soa.Colors[colorIndex]?.Remove(index);
          }

          return;
        }

        soa.Colors ??= new SparseList<IColor>?[MaterialConstants.MAX_COLORS];
        var channel = soa.Colors[colorIndex] ??= new(soa.LocalPositions.Count);
        channel[index] = color;
      }

      public void SetColor(int colorIndex, Vector4? color)
        => this.SetColor(colorIndex,
                         color != null
                             ? FinColor.FromRgbaFloats(
                                 color.Value.X,
                                 color.Value.Y,
                                 color.Value.Z,
                                 color.Value.W)
                             : null);

      public void SetColor(int colorIndex, IReadOnlyVector4? color)
        => this.SetColor(colorIndex,
                         color != null
                             ? FinColor.FromRgbaFloats(
                                 color.X,
                                 color.Y,
                                 color.Z,
                                 color.W)
                             : null);

      public void SetColorBytes(byte r, byte g, byte b, byte a)
        => this.SetColor(FinColor.FromRgbaBytes(r, g, b, a));

      public void SetColorBytes(
          int colorIndex,
          byte r,
          byte g,
          byte b,
          byte a)
        => this.SetColor(colorIndex, FinColor.FromRgbaBytes(r, g, b, a));

      public int ColorCount {
        get {
          var colors = soa.Colors;
          if (colors == null) {
            return 0;
          }

          for (var c = colors.Length - 1; c >= 0; --c) {
            if (colors[c]?.Has(index) ?? false) {
              return c + 1;
            }
          }

          return 0;
        }
      }

      public IColor? GetColor() => this.GetColor(0);

      public IColor? GetColor(int colorIndex)
        => soa.Colors != null &&
           (uint) colorIndex < (uint) soa.Colors.Length &&
           (soa.Colors[colorIndex]?.TryGetValue(index, out var color) ?? false)
            ? color
            : null;


      public int UvCount {
        get {
          var uvs = soa.Uvs;
          if (uvs == null) {
            return 0;
          }

          for (var c = uvs.Length - 1; c >= 0; --c) {
            if (uvs[c]?.Has(index) ?? false) {
              return c + 1;
            }
          }

          return 0;
        }
      }

      public void SetUv(Vector2? uv)
        => this.SetUvImpl_(0, uv);

      public void SetUv(IReadOnlyVector2? uv)
        => this.SetUv(uv != null ? new Vector2(uv.X, uv.Y) : null);

      public void SetUv(float u, float v)
        => this.SetUvImpl_(0, new Vector2(u, v));

      public void SetUv(int uvIndex, Vector2? uv)
        => this.SetUvImpl_(uvIndex, uv);

      private void SetUvImpl_(int uvIndex, Vector2? uv) {
        if (uv == null) {
          if (soa.Uvs != null &&
              (uint) uvIndex < (uint) soa.Uvs.Length) {
            soa.Uvs[uvIndex]?.Remove(index);
          }

          return;
        }

        soa.Uvs ??= new SparseList<Vector2>?[MaterialConstants.MAX_UVS];
        var channel = soa.Uvs[uvIndex] ??= new(soa.LocalPositions.Count);
        channel[index] = uv.Value;
      }

      public void SetUv(int uvIndex, float u, float v)
        => this.SetUv(uvIndex, new Vector2(u, v));

      public Vector2? GetUv() => this.GetUv(0);

      public Vector2? GetUv(int uvIndex)
        => soa.Uvs != null &&
           (uint) uvIndex < (uint) soa.Uvs.Length &&
           (soa.Uvs[uvIndex]?.TryGetValue(index, out var uv) ?? false)
            ? uv
            : null;


      public IReadOnlyBoneWeights? BoneWeights
        => soa.BoneWeights != null &&
           soa.BoneWeights.TryGetValue(index, out var boneWeights)
            ? boneWeights
            : null;

      public void SetBoneWeights(IReadOnlyBoneWeights boneWeights) {
        soa.BoneWeights ??= new(soa.LocalPositions.Count);
        soa.BoneWeights[index] = boneWeights;
      }


      public override string ToString()
        => $"{this.Index}: {this.LocalPosition}";
    }
  }
}