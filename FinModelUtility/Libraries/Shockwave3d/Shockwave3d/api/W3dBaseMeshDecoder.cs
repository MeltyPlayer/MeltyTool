using System;
using System.Collections.Generic;
using System.Numerics;


namespace shockwave3d.api;

public sealed class W3dMesh {
  public required IReadOnlyList<Vector3> Positions { get; init; }
  public required IReadOnlyList<Vector3> Normals { get; init; }
  public required IReadOnlyList<Vector4> DiffuseColors { get; init; }
  public required IReadOnlyList<Vector4> SpecularColors { get; init; }
  public required IReadOnlyList<Vector2> Uvs { get; init; }

  public required IReadOnlyList<W3dFace> Faces { get; init; }
}

public sealed class W3dFace {
  public required uint ShadingId { get; init; }
  public required IReadOnlyList<W3dVertex> Vertices { get; init; }
}

public sealed class W3dVertex {
  public required uint PositionIndex { get; init; }
  public required int NormalIndex { get; init; }
  public required int DiffuseColorIndex { get; init; }
  public required int SpecularColorIndex { get; init; }
  public required int UvIndex { get; init; }
}

public static class W3dBaseMeshDecoder {
  // Standard IFX / W3D Arithmetic Context IDs for Base Mesh Continuation
  private const uint CONTEXT_BASE_POSITION_DIFF_SIGNS_ = 0x01;
  private const uint CONTEXT_BASE_POSITION_DIFF_X_ = 0x02;
  private const uint CONTEXT_BASE_POSITION_DIFF_Y_ = 0x03;
  private const uint CONTEXT_BASE_POSITION_DIFF_Z_ = 0x04;

  private const uint CONTEXT_BASE_NORMAL_DIFF_SIGNS_ = 0x05;
  private const uint CONTEXT_BASE_NORMAL_DIFF_X_ = 0x06;
  private const uint CONTEXT_BASE_NORMAL_DIFF_Y_ = 0x07;
  private const uint CONTEXT_BASE_NORMAL_DIFF_Z_ = 0x08;

  private const uint CONTEXT_BASE_DIFFUSE_COLOR_DIFF_SIGNS_  = 0x09;
  private const uint CONTEXT_BASE_DIFFUSE_COLOR_DIFF_R_      = 0x0A;
  private const uint CONTEXT_BASE_DIFFUSE_COLOR_DIFF_G_      = 0x0A; // R, G, B, A share the channel context in IFX
  private const uint CONTEXT_BASE_DIFFUSE_COLOR_DIFF_B_      = 0x0A;
  private const uint CONTEXT_BASE_DIFFUSE_COLOR_DIFF_A_      = 0x0A;

  private const uint CONTEXT_BASE_SPECULAR_COLOR_DIFF_SIGNS_ = 0x0B;
  private const uint CONTEXT_BASE_SPECULAR_COLOR_DIFF_R_     = 0x0C;
  private const uint CONTEXT_BASE_SPECULAR_COLOR_DIFF_G_     = 0x0C;
  private const uint CONTEXT_BASE_SPECULAR_COLOR_DIFF_B_     = 0x0C;
  private const uint CONTEXT_BASE_SPECULAR_COLOR_DIFF_A_     = 0x0C;

  private const uint CONTEXT_BASE_DIFFUSE_COLOR_INDEX_      = 0x15;
  private const uint CONTEXT_BASE_SPECULAR_COLOR_INDEX_     = 0x16;

  private const uint CONTEXT_BASE_TEX_COORD_DIFF_SIGNS_ = 0x0D;
  private const uint CONTEXT_BASE_TEX_COORD_DIFF_U_ = 0x0E;
  private const uint CONTEXT_BASE_TEX_COORD_DIFF_V_ = 0x0F;

  private const uint CONTEXT_BASE_SHADING_ID_ = 0x12;
  private const uint CONTEXT_BASE_POS_INDEX_ = 0x13;
  private const uint CONTEXT_BASE_NORMAL_INDEX_ = 0x14;
  private const uint CONTEXT_BASE_TEX_COORD_INDEX_ = 0x17;

  public static W3dMesh DecodeBaseMesh(
      ReadOnlySpan<byte> bitStreamBytes,
      int basePositionCount,
      int baseNormalCount,
      int baseDiffuseColorCount,
      int baseSpecularColorCount,
      int baseTexCoordCount,
      int faceCount,
      uint shadingAttributes,
      float posInvQuant,
      float normalInvQuant,
      float diffuseColorInvQuant,
      float specularColorInvQuant,
      float texCoordInvQuant) {
    var reader = new W3dBitStreamReader(bitStreamBytes);

    // 1. Decode Base Positions (delta-predicted from previous vertex)
    var positions = new Vector3[basePositionCount];
    Vector3 prevPos = Vector3.Zero;

    for (int i = 0; i < basePositionCount; i++) {
      // Each axis has its own sign bit (packed into a 3-bit sign mask) and magnitude
      uint signMask = reader.ReadCompressedU32(CONTEXT_BASE_POSITION_DIFF_SIGNS_);
      int dx = (int) reader.ReadCompressedU32(CONTEXT_BASE_POSITION_DIFF_X_) *
               ((signMask & 1) != 0 ? -1 : 1);
      int dy = (int) reader.ReadCompressedU32(CONTEXT_BASE_POSITION_DIFF_Y_) *
               ((signMask & 2) != 0 ? -1 : 1);
      int dz = (int) reader.ReadCompressedU32(CONTEXT_BASE_POSITION_DIFF_Z_) *
               ((signMask & 4) != 0 ? -1 : 1);

      Vector3 pos = prevPos + new Vector3(dx, dy, dz) * posInvQuant;
      positions[i] = pos;
      prevPos = pos;
    }

    // 2. Decode Base Normals
    var normals = new Vector3[baseNormalCount];
    Vector3 prevNormal = Vector3.Zero;

    for (int i = 0; i < baseNormalCount; i++) {
      uint signMask = reader.ReadCompressedU32(CONTEXT_BASE_NORMAL_DIFF_SIGNS_);
      int nx = (int) reader.ReadCompressedU32(CONTEXT_BASE_NORMAL_DIFF_X_) *
               ((signMask & 1) != 0 ? -1 : 1);
      int ny = (int) reader.ReadCompressedU32(CONTEXT_BASE_NORMAL_DIFF_Y_) *
               ((signMask & 2) != 0 ? -1 : 1);
      int nz = (int) reader.ReadCompressedU32(CONTEXT_BASE_NORMAL_DIFF_Z_) *
               ((signMask & 4) != 0 ? -1 : 1);

      Vector3 norm
          = Vector3.Normalize(prevNormal +
                              new Vector3(nx, ny, nz) * normalInvQuant);
      normals[i] = norm;
      prevNormal = norm;
    }

    // 3. Decode Base Diffuse Colors
    var diffuseColors = new Vector4[baseDiffuseColorCount];
    Vector4 prevDiffuse = Vector4.Zero;

    for (int i = 0; i < baseDiffuseColorCount; i++)
    {
      uint signMask = reader.ReadCompressedU32(CONTEXT_BASE_DIFFUSE_COLOR_DIFF_SIGNS_); // 4-bit mask (R=1, G=2, B=4, A=8)
      int dr = (int)reader.ReadCompressedU32(CONTEXT_BASE_DIFFUSE_COLOR_DIFF_R_) * ((signMask & 1) != 0 ? -1 : 1);
      int dg = (int)reader.ReadCompressedU32(CONTEXT_BASE_DIFFUSE_COLOR_DIFF_G_) * ((signMask & 2) != 0 ? -1 : 1);
      int db = (int)reader.ReadCompressedU32(CONTEXT_BASE_DIFFUSE_COLOR_DIFF_B_) * ((signMask & 4) != 0 ? -1 : 1);
      int da = (int)reader.ReadCompressedU32(CONTEXT_BASE_DIFFUSE_COLOR_DIFF_A_) * ((signMask & 8) != 0 ? -1 : 1);

      Vector4 color = prevDiffuse + new Vector4(dr, dg, db, da) * diffuseColorInvQuant;
      diffuseColors[i] = color;
      prevDiffuse = color;
    }

    // 4. Decode Base Specular Colors
    var specularColors = new Vector4[baseSpecularColorCount];
    Vector4 prevSpecular = Vector4.Zero;

    for (int i = 0; i < baseSpecularColorCount; i++)
    {
      uint signMask = reader.ReadCompressedU32(CONTEXT_BASE_SPECULAR_COLOR_DIFF_SIGNS_); // 4-bit mask (R=1, G=2, B=4, A=8)
      int sr = (int)reader.ReadCompressedU32(CONTEXT_BASE_SPECULAR_COLOR_DIFF_R_) * ((signMask & 1) != 0 ? -1 : 1);
      int sg = (int)reader.ReadCompressedU32(CONTEXT_BASE_SPECULAR_COLOR_DIFF_G_) * ((signMask & 2) != 0 ? -1 : 1);
      int sb = (int)reader.ReadCompressedU32(CONTEXT_BASE_SPECULAR_COLOR_DIFF_B_) * ((signMask & 4) != 0 ? -1 : 1);
      int sa = (int)reader.ReadCompressedU32(CONTEXT_BASE_SPECULAR_COLOR_DIFF_A_) * ((signMask & 8) != 0 ? -1 : 1);

      Vector4 color = prevSpecular + new Vector4(sr, sg, sb, sa) * specularColorInvQuant;
      specularColors[i] = color;
      prevSpecular = color;
    }

    // 3. Decode Base TexCoords (UVs)
    var uvs = new Vector2[baseTexCoordCount];
    Vector2 prevUv = Vector2.Zero;

    for (int i = 0; i < baseTexCoordCount; i++) {
      uint signMask = reader.ReadCompressedU32(CONTEXT_BASE_TEX_COORD_DIFF_SIGNS_);
      int du = (int) reader.ReadCompressedU32(CONTEXT_BASE_TEX_COORD_DIFF_U_) *
               ((signMask & 1) != 0 ? -1 : 1);
      int dv = (int) reader.ReadCompressedU32(CONTEXT_BASE_TEX_COORD_DIFF_V_) *
               ((signMask & 2) != 0 ? -1 : 1);

      Vector2 uv = prevUv + new Vector2(du, dv) * texCoordInvQuant;
      uvs[i] = uv;
      prevUv = uv;
    }

    var faces = new List<W3dFace>();

    // 4. Decode Base Faces
    for (int f = 0; f < faceCount; f++) {
      uint shadingId = reader.ReadCompressedU32(CONTEXT_BASE_SHADING_ID_);
      bool hasDiffuse  = (shadingAttributes & 0x01) != 0 && baseDiffuseColorCount > 0;
      bool hasSpecular = (shadingAttributes & 0x02) != 0 && baseSpecularColorCount > 0;

      var vertices = new W3dVertex[3];

      for (int corner = 0; corner < 3; corner++) {
        uint posIdx = reader.ReadCompressedU32(CONTEXT_BASE_POS_INDEX_);
        var normIdx = baseNormalCount > 0
            ? (int) reader.ReadCompressedU32(CONTEXT_BASE_NORMAL_INDEX_)
            : -1;
        var diffIdx = hasDiffuse
            ? (int) reader.ReadCompressedU32(CONTEXT_BASE_DIFFUSE_COLOR_INDEX_)
            : -1;
        var specIdx = hasSpecular
            ? (int) reader.ReadCompressedU32(CONTEXT_BASE_SPECULAR_COLOR_INDEX_)
            : -1;
        var uvIdx = baseTexCoordCount > 0
            ? (int) reader.ReadCompressedU32(CONTEXT_BASE_TEX_COORD_INDEX_)
            : -1;

        vertices[corner] = new W3dVertex {
            PositionIndex = posIdx,
            NormalIndex = normIdx,
            DiffuseColorIndex = diffIdx,
            SpecularColorIndex = specIdx,
            UvIndex = uvIdx,
        };
      }

      faces.Add(new W3dFace {
          ShadingId = shadingId,
          Vertices = vertices,
      });
    }

    return new W3dMesh {
        Positions = positions,
        Normals = normals,
        DiffuseColors = diffuseColors,
        SpecularColors = specularColors,
        Uvs = uvs,
        Faces = faces
    };
  }
}