using System.Collections.Generic;
using System.Drawing;
using System.Numerics;

using fin.color;
using fin.data.indexable;
using fin.data.lists;
using fin.math.xyz;

using readOnly;

namespace fin.model;

public interface IReadOnlyVertexSoa {
  IReadOnlyList<Vector3> LocalPositions { get; }
  IReadOnlySparseList<Vector3>? LocalNormals { get; }
  IReadOnlySparseList<Vector4>? LocalTangents { get; }
  IReadOnlyList<IReadOnlySparseList<IColor>?>? Colors { get; }
  IReadOnlyList<IReadOnlySparseList<Vector2>?>? Uvs { get; }
  IReadOnlySparseList<IReadOnlyBoneWeights>? BoneWeights { get; }
}

[GenerateReadOnly]
public partial interface IVertex : IIndexable {
  new IReadOnlyBoneWeights? BoneWeights { get; }
  new Vector3 LocalPosition { get; }

  void SetBoneWeights(IReadOnlyBoneWeights boneWeights);

  void SetLocalPosition(in Vector3 localPosition);
  void SetLocalPosition(IReadOnlyXyz localPosition);
  void SetLocalPosition(float x, float y, float z);

  [Const]
  bool TryGetLocalNormal(out Vector3 localNormal);
  void SetLocalNormal(Vector3 localNormal);
  void SetLocalNormal(IReadOnlyXyz localNormal);
  void SetLocalNormal(float x, float y, float z);
  void ClearLocalNormal();

  [Const]
  bool TryGetLocalTangent(out Vector4 localTangent);
  void SetLocalTangent(Vector4 localTangent);
  void SetLocalTangent(IReadOnlyVector4 localTangent);
  void SetLocalTangent(float x, float y, float z, float w);

  [Const]
  new IColor? GetColor();
  
  void SetColor(Color? color);
  void SetColor(IColor? color);
  void SetColor(Vector4? color);
  void SetColor(IReadOnlyVector4? color);
  void SetColorBytes(byte r, byte g, byte b, byte a);

  new int ColorCount { get; }

  [Const]
  new IColor? GetColor(int colorIndex);

  void SetColor(int colorIndex, Color? color);
  void SetColor(int colorIndex, IColor? color);
  void SetColor(int colorIndex, Vector4? color);
  void SetColor(int colorIndex, IReadOnlyVector4? color);

  void SetColorBytes(int colorIndex,
                     byte r,
                     byte g,
                     byte b,
                     byte a);

  [Const]
  new Vector2? GetUv();

  void SetUv(Vector2? uv);
  void SetUv(IReadOnlyVector2? uv);
  void SetUv(float u, float v);

  new int UvCount { get; }

  [Const]
  new Vector2? GetUv(int uvIndex);

  void SetUv(int uvIndex, Vector2? uv);
  void SetUv(int uvIndex, float u, float v);
}