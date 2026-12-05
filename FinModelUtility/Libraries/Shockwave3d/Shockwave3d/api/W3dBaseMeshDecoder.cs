using System.Numerics;
using shockwave3d.schema.w3d;

namespace shockwave3d.api;

public sealed class W3dSubmeshDesc {
  public required string ShaderName { get; init; }
  public required string MaterialName { get; init; }
  public required uint ShadingAttributes { get; init; }
  public required int TextureLayerCount { get; init; }
}

public sealed class W3dMesh {
  public required string Name { get; init; }
  public required IReadOnlyList<W3dSubmeshDesc> Submeshes { get; init; }
  public required IReadOnlyList<Vector3> Positions { get; init; }
  public required IReadOnlyList<Vector3> Normals { get; init; }
  public required IReadOnlyList<Vector4> DiffuseColors { get; init; }
  public required IReadOnlyList<Vector4> SpecularColors { get; init; }
  public required IReadOnlyList<Vector4> Uvs { get; init; }
  public required IReadOnlyList<W3dFace> Faces { get; init; }
}

public sealed class W3dFace {
  public required uint ShadingId { get; set; }
  public required W3dVertex[] Vertices { get; init; }
}

public sealed class W3dVertex {
  public required uint PositionIndex { get; set; }
  public required int NormalIndex { get; set; }
  public required int DiffuseColorIndex { get; set; }
  public required int SpecularColorIndex { get; set; }
  public required int[] UvIndices { get; init; }
}

public static class W3dBaseMeshDecoder {
  // Base Mesh Adaptive Context IDs (IFXACContext.h)
  private const uint CONTEXT_BASE_POSITION_DIFF_X_ = 0x02;
  private const uint CONTEXT_BASE_POSITION_DIFF_Y_ = 0x03;
  private const uint CONTEXT_BASE_POSITION_DIFF_Z_ = 0x04;

  private const uint CONTEXT_BASE_NORMAL_DIFF_X_ = 0x06;
  private const uint CONTEXT_BASE_NORMAL_DIFF_Y_ = 0x07;
  private const uint CONTEXT_BASE_NORMAL_DIFF_Z_ = 0x08;

  private const uint CONTEXT_BASE_DIFFUSE_COLOR_DIFF_ = 0x0A;
  private const uint CONTEXT_BASE_SPECULAR_COLOR_DIFF_ = 0x0C;

  private const uint CONTEXT_BASE_TEX_COORD_DIFF_U_ = 0x0E;
  private const uint CONTEXT_BASE_TEX_COORD_DIFF_V_ = 0x0F;
  private const uint CONTEXT_BASE_TEX_COORD_DIFF_S_ = 0x10;
  private const uint CONTEXT_BASE_TEX_COORD_DIFF_T_ = 0x11;

  private const uint CONTEXT_BASE_SHADING_ID_ = 0x12;
  private const uint CONTEXT_BASE_POS_INDEX_ = 0x13;
  private const uint CONTEXT_BASE_NORMAL_INDEX_ = 0x14;
  private const uint CONTEXT_BASE_DIFFUSE_COLOR_INDEX_ = 0x15;
  private const uint CONTEXT_BASE_SPECULAR_COLOR_INDEX_ = 0x16;
  private const uint CONTEXT_BASE_TEX_COORD_INDEX_ = 0x17;

  // Progressive CLOD contexts (IFXACContext.h)
  private const uint CONTEXT_CLOD_POS_SIGNS_ = 20;
  private const uint CONTEXT_CLOD_POS_DIFF_X_ = 21;
  private const uint CONTEXT_CLOD_POS_DIFF_Y_ = 22;
  private const uint CONTEXT_CLOD_POS_DIFF_Z_ = 23;

  private const uint CONTEXT_CLOD_NUM_NEW_DIFFUSE_ = 99;
  private const uint CONTEXT_CLOD_DIFFUSE_SIGNS_ = 100;
  private const uint CONTEXT_CLOD_DIFFUSE_DIFF_R_ = 60;
  private const uint CONTEXT_CLOD_DIFFUSE_DIFF_G_ = 61;
  private const uint CONTEXT_CLOD_DIFFUSE_DIFF_B_ = 62;
  private const uint CONTEXT_CLOD_DIFFUSE_DIFF_A_ = 63;

  private const uint CONTEXT_CLOD_NUM_NEW_SPECULAR_ = 101;
  private const uint CONTEXT_CLOD_SPECULAR_SIGNS_ = 102;

  private const uint CONTEXT_CLOD_NUM_NEW_TEX_COORDS_ = 123;
  private const uint CONTEXT_CLOD_TEX_COORD_SIGNS_ = 103;
  private const uint CONTEXT_CLOD_TEX_COORD_DIFF_U_ = 33;
  private const uint CONTEXT_CLOD_TEX_COORD_DIFF_V_ = 34;
  private const uint CONTEXT_CLOD_TEX_COORD_DIFF_S_ = 35;
  private const uint CONTEXT_CLOD_TEX_COORD_DIFF_T_ = 36;

  private const uint CONTEXT_CLOD_NUM_NEW_FACES_ = 1;
  private const uint CONTEXT_CLOD_SHADING_ID_ = 65;
  private const uint CONTEXT_CLOD_ORIENTATION_ = 2;
  private const uint CONTEXT_CLOD_THIRD_POS_TYPE_ = 3;
  private const uint CONTEXT_CLOD_THIRD_POS_LOCAL_ = 4;
  private const uint CONTEXT_CLOD_MOVE_ = 15;
  private const uint CONTEXT_CLOD_DIFFUSE_INDEX_ = 0x30;
  private const uint CONTEXT_CLOD_SPECULAR_INDEX_ = 0x31;
  private const uint CONTEXT_CLOD_TEX_COORD_INDEX_ = 0x32;

  private const uint CONTEXT_CLOD_NUM_NEW_NORMALS_ = 40;
  private const uint CONTEXT_CLOD_NORMAL_SIGNS_ = 41;
  private const uint CONTEXT_CLOD_NORMAL_DIFF_X_ = 42;
  private const uint CONTEXT_CLOD_NORMAL_DIFF_Y_ = 43;
  private const uint CONTEXT_CLOD_NORMAL_DIFF_Z_ = 44;
  private const uint CONTEXT_CLOD_NORMAL_INDEX_ = 45;

  public static W3dMesh DecodeMesh(
    MeshDeclarationBlockData declaration,
    MeshBlockData meshBlock) {
    int shaderCount = declaration.MeshData.Length;
    int texLayerCount = declaration.TexLayerNames.Length;

    var submeshes = new W3dSubmeshDesc[shaderCount];
    int maxNormalCount = 0;
    int maxDiffuseColorCount = 0;
    int maxSpecularColorCount = 0;
    int maxTexCoordCount = 0;

    for (int i = 0; i < shaderCount; i++) {
      var shaderData = declaration.MeshData[i];
      submeshes[i] = new W3dSubmeshDesc {
        ShaderName = declaration.ShaderNames[i].Value,
        MaterialName = declaration.MaterialNames[i].Value,
        ShadingAttributes = shaderData.MeshAttributes,
        TextureLayerCount = texLayerCount,
      };

      maxNormalCount += (int) shaderData.NormalCount;
      maxDiffuseColorCount += (int) shaderData.DiffuseColorCount;
      maxSpecularColorCount += (int) shaderData.SpecularColorCount;
      maxTexCoordCount += (int) shaderData.TexCoordCount;
    }

    int startResolution = (int) meshBlock.StartResolution;
    int endResolution = (int) meshBlock.EndResolution;
    int baseFaceCount = (int) meshBlock.BaseFaceCount;

    float posInvQuant = declaration.PositionInverseQuantizationFactor;
    float normalInvQuant = declaration.NormalInverseQuantizationFactor;
    float texCoordInvQuant = declaration.TexCoordInverseQuantizationFactor;
    float colorInvQuant = declaration.ColorInverseQuantizationFactor;
    float specularColorInvQuant
      = declaration.SpecularColorInverseQuantizationFactor;

    var reader = new W3dBitStreamReader(meshBlock.MeshBytes);

    var positions = new List<Vector3>(endResolution);
    var normals = new List<Vector3>(maxNormalCount);
    var diffuseColors = new List<Vector4>(maxDiffuseColorCount);
    var specularColors = new List<Vector4>(maxSpecularColorCount);
    var uvs = new List<Vector4>(maxTexCoordCount);
    var faces = new List<W3dFace>();

    // 1. Base Positions (0 .. startResolution - 1)
    Vector3 prevPos = Vector3.Zero;
    for (int i = 0; i < startResolution; i++) {
      uint signMask = reader.ReadU32(3);
      int dx = (int) reader.ReadCompressedU32(CONTEXT_BASE_POSITION_DIFF_X_) *
               ((signMask & 1) != 0 ? -1 : 1);
      int dy = (int) reader.ReadCompressedU32(CONTEXT_BASE_POSITION_DIFF_Y_) *
               ((signMask & 2) != 0 ? -1 : 1);
      int dz = (int) reader.ReadCompressedU32(CONTEXT_BASE_POSITION_DIFF_Z_) *
               ((signMask & 4) != 0 ? -1 : 1);

      Vector3 pos = prevPos + new Vector3(dx, dy, dz) * posInvQuant;
      positions.Add(pos);
      prevPos = pos;
    }

    // 2. Base Faces (0 .. baseFaceCount - 1)
    for (int f = 0; f < baseFaceCount; f++) {
      uint shadingId
        = reader.ReadDynamicIndex(CONTEXT_BASE_SHADING_ID_, submeshes.Length);
      var submesh = submeshes[(int) shadingId];

      bool hasDiffuse = (submesh.ShadingAttributes & 0x01) != 0 &&
                        diffuseColors.Count > 0;
      bool hasSpecular = (submesh.ShadingAttributes & 0x02) != 0 &&
                         specularColors.Count > 0;
      int activeTexLayers = uvs.Count > 0 ? submesh.TextureLayerCount : 0;

      var vertices = new W3dVertex[3];
      for (int corner = 0; corner < 3; corner++) {
        uint posIdx
          = reader.ReadDynamicIndex(CONTEXT_BASE_POS_INDEX_, positions.Count);
        int normIdx = normals.Count > 0
          ? (int) reader.ReadDynamicIndex(CONTEXT_BASE_NORMAL_INDEX_,
                                          normals.Count)
          : -1;
        int diffIdx = hasDiffuse
          ? (int) reader.ReadDynamicIndex(CONTEXT_BASE_DIFFUSE_COLOR_INDEX_,
                                          diffuseColors.Count)
          : -1;
        int specIdx = hasSpecular
          ? (int) reader.ReadDynamicIndex(CONTEXT_BASE_SPECULAR_COLOR_INDEX_,
                                          specularColors.Count)
          : -1;

        var uvIndices = new int[activeTexLayers];
        for (int layer = 0; layer < activeTexLayers; layer++)
          uvIndices[layer]
            = (int) reader.ReadDynamicIndex(CONTEXT_BASE_TEX_COORD_INDEX_,
                                            uvs.Count);

        vertices[corner] = new W3dVertex {
          PositionIndex = posIdx,
          NormalIndex = normIdx,
          DiffuseColorIndex = diffIdx,
          SpecularColorIndex = specIdx,
          UvIndices = uvIndices,
        };
      }

      faces.Add(new W3dFace {
        ShadingId = shadingId,
        Vertices = vertices,
      });
    }

    // 3. Progressive CLOD Resolution Updates (startResolution .. endResolution - 1)
    for (int r = startResolution; r < endResolution; r++) {
      uint splitPosIdx = reader.ReadStaticIndex(r);
      Vector3 splitPos = positions[(int) splitPosIdx];

      // New Diffuse Colors
      if (maxDiffuseColorCount > 0) {
        uint newDiffCount
          = reader.ReadCompressedU16(CONTEXT_CLOD_NUM_NEW_DIFFUSE_);
        if (newDiffCount > maxDiffuseColorCount - diffuseColors.Count)
          throw new InvalidDataException($"Mesh '{meshBlock.Name}' adds {newDiffCount} diffuse colors at resolution {r}, exceeding the remaining capacity of {maxDiffuseColorCount - diffuseColors.Count}.");

        for (uint i = 0; i < newDiffCount; i++) {
          uint signs = reader.ReadCompressedU8(CONTEXT_CLOD_DIFFUSE_SIGNS_);
          int dr = (int) reader.ReadCompressedU32(CONTEXT_CLOD_DIFFUSE_DIFF_R_) *
                   ((signs & 1) != 0 ? -1 : 1);
          int dg = (int) reader.ReadCompressedU32(CONTEXT_CLOD_DIFFUSE_DIFF_G_) *
                   ((signs & 2) != 0 ? -1 : 1);
          int db = (int) reader.ReadCompressedU32(CONTEXT_CLOD_DIFFUSE_DIFF_B_) *
                   ((signs & 4) != 0 ? -1 : 1);
          int da = (int) reader.ReadCompressedU32(CONTEXT_CLOD_DIFFUSE_DIFF_A_) *
                   ((signs & 8) != 0 ? -1 : 1);
          diffuseColors.Add(new Vector4(dr, dg, db, da) * colorInvQuant);
        }
      }

      // New Specular Colors
      if (maxSpecularColorCount > 0) {
        uint newSpecCount
          = reader.ReadCompressedU16(CONTEXT_CLOD_NUM_NEW_SPECULAR_);
        if (newSpecCount > maxSpecularColorCount - specularColors.Count)
          throw new InvalidDataException($"Mesh '{meshBlock.Name}' adds {newSpecCount} specular colors at resolution {r}, exceeding the remaining capacity of {maxSpecularColorCount - specularColors.Count}.");

        for (uint i = 0; i < newSpecCount; i++) {
          uint signs = reader.ReadCompressedU8(CONTEXT_CLOD_SPECULAR_SIGNS_);

          int sr = (int) reader.ReadCompressedU32(CONTEXT_CLOD_DIFFUSE_DIFF_R_) *
                   ((signs & 1) != 0 ? -1 : 1);
          int sg = (int) reader.ReadCompressedU32(CONTEXT_CLOD_DIFFUSE_DIFF_G_) *
                   ((signs & 2) != 0 ? -1 : 1);
          int sb = (int) reader.ReadCompressedU32(CONTEXT_CLOD_DIFFUSE_DIFF_B_) *
                   ((signs & 4) != 0 ? -1 : 1);
          int sa = (int) reader.ReadCompressedU32(CONTEXT_CLOD_DIFFUSE_DIFF_A_) *
                   ((signs & 8) != 0 ? -1 : 1);
          specularColors.Add(
            new Vector4(sr, sg, sb, sa) * specularColorInvQuant);
        }
      }

      // New TexCoords (4D: U, V, S, T)
      if (maxTexCoordCount > 0) {
        uint newUvCount
          = reader.ReadCompressedU16(CONTEXT_CLOD_NUM_NEW_TEX_COORDS_);
        if (newUvCount > maxTexCoordCount - uvs.Count)
          throw new InvalidDataException($"Mesh '{meshBlock.Name}' adds too many texture coordinates at resolution {r}.");

        for (uint i = 0; i < newUvCount; i++) {
          uint signs = reader.ReadCompressedU8(CONTEXT_CLOD_TEX_COORD_SIGNS_);
          int du = (int) reader.ReadCompressedU32(
                     CONTEXT_CLOD_TEX_COORD_DIFF_U_) *
                   ((signs & 1) != 0 ? -1 : 1);
          int dv = (int) reader.ReadCompressedU32(
                     CONTEXT_CLOD_TEX_COORD_DIFF_V_) *
                   ((signs & 2) != 0 ? -1 : 1);
          int ds = (int) reader.ReadCompressedU32(
                     CONTEXT_CLOD_TEX_COORD_DIFF_S_) *
                   ((signs & 4) != 0 ? -1 : 1);
          int dt = (int) reader.ReadCompressedU32(
                     CONTEXT_CLOD_TEX_COORD_DIFF_T_) *
                   ((signs & 8) != 0 ? -1 : 1);
          uvs.Add(new Vector4(du, dv, ds, dt) * texCoordInvQuant);
        }
      }

      // New Faces created by the vertex split
      uint newFaceCount = reader.ReadCompressedU32(CONTEXT_CLOD_NUM_NEW_FACES_);
      uint maxFaceCount = (uint) declaration.MeshData.Sum(shader => shader.FaceCount);
      if (newFaceCount > maxFaceCount - faces.Count)
        throw new InvalidDataException($"Mesh '{meshBlock.Name}' adds {newFaceCount} faces at resolution {r}, exceeding the remaining capacity of {maxFaceCount - faces.Count}.");

      int firstNewFaceIdx = faces.Count;
      for (uint f = 0; f < newFaceCount; f++) {
        uint shadingId = reader.ReadCompressedU32(CONTEXT_CLOD_SHADING_ID_);
        if (shadingId >= submeshes.Length)
          throw new InvalidDataException($"Mesh '{meshBlock.Name}' has an invalid shading ID at resolution {r}.");

        var submesh = submeshes[(int) shadingId];
        uint orientation = reader.ReadCompressedU8(CONTEXT_CLOD_ORIENTATION_);
        uint thirdPosType = reader.ReadCompressedU8(CONTEXT_CLOD_THIRD_POS_TYPE_);
        uint thirdPosIdx = thirdPosType switch {
          1 => reader.ReadCompressedU32(CONTEXT_CLOD_THIRD_POS_LOCAL_),
          2 => reader.ReadStaticIndex(r),
          _ => throw new InvalidDataException($"Mesh '{meshBlock.Name}' has an invalid third-position type at resolution {r}.")
        };
        uint[] cornerPositions = orientation switch {
          1 => [splitPosIdx, (uint) r, thirdPosIdx],
          2 => [(uint) r, splitPosIdx, thirdPosIdx],
          _ => throw new InvalidDataException($"Mesh '{meshBlock.Name}' has an invalid face orientation at resolution {r}.")
        };
        bool hasDiffuse = (submesh.ShadingAttributes & 0x01) != 0 &&
                          diffuseColors.Count > 0;
        bool hasSpecular = (submesh.ShadingAttributes & 0x02) != 0 &&
                           specularColors.Count > 0;
        int activeTexLayers = uvs.Count > 0 ? submesh.TextureLayerCount : 0;
        var vertices = new W3dVertex[3];
        for (int c = 0; c < 3; c++) {
          int diffIdx = hasDiffuse
            ? (int) reader.ReadDynamicIndex(CONTEXT_CLOD_DIFFUSE_INDEX_,
                                            diffuseColors.Count)
            : -1;
          int specIdx = hasSpecular
            ? (int) reader.ReadDynamicIndex(CONTEXT_CLOD_SPECULAR_INDEX_,
                                            specularColors.Count)
            : -1;
          var uvIndices = new int[activeTexLayers];
          for (int layer = 0; layer < activeTexLayers; layer++)
            uvIndices[layer]
              = (int) reader.ReadDynamicIndex(CONTEXT_CLOD_TEX_COORD_INDEX_,
                                              uvs.Count);
          vertices[c] = new W3dVertex {
            PositionIndex = cornerPositions[c],
            NormalIndex = -1,
            DiffuseColorIndex = diffIdx,
            SpecularColorIndex = specIdx,
            UvIndices = uvIndices,
          };
        }

        faces.Add(new W3dFace {
          ShadingId = shadingId,
          Vertices = vertices,
        });
      }

      // Update existing faces attached to splitPosIdx (Stay vs. Move to vertex r)
      var movedCorners = new List<W3dVertex>();
      for (int f = 0; f < firstNewFaceIdx; f++) {
        var face = faces[f];
        var submesh = submeshes[(int) face.ShadingId];
        bool hasDiffuse = (submesh.ShadingAttributes & 0x01) != 0 &&
                          diffuseColors.Count > 0;
        bool hasSpecular = (submesh.ShadingAttributes & 0x02) != 0 &&
                           specularColors.Count > 0;
        int activeTexLayers = uvs.Count > 0 ? submesh.TextureLayerCount : 0;
        for (int c = 0; c < 3; c++) {
          var v = face.Vertices[c];
          if (v.PositionIndex != splitPosIdx)
            continue;
          uint move = reader.ReadU32(1);
          if (move == 1) {
            v.PositionIndex = (uint) r;
            movedCorners.Add(v);
          }

          if (hasDiffuse && reader.ReadU32(1) == 0)
            v.DiffuseColorIndex
              = (int) reader.ReadDynamicIndex(CONTEXT_CLOD_DIFFUSE_INDEX_,
                                              diffuseColors.Count);
          if (hasSpecular && reader.ReadU32(1) == 0)
            v.SpecularColorIndex
              = (int) reader.ReadDynamicIndex(CONTEXT_CLOD_SPECULAR_INDEX_,
                                              specularColors.Count);
          for (int layer = 0; layer < activeTexLayers; layer++) {
            if (reader.ReadU32(1) == 0)
              v.UvIndices[layer]
                = (int) reader.ReadDynamicIndex(CONTEXT_CLOD_TEX_COORD_INDEX_,
                                                uvs.Count);
          }
        }
      }

      uint posSigns = reader.ReadCompressedU8(CONTEXT_CLOD_POS_SIGNS_);
      int dx = (int) reader.ReadCompressedU32(CONTEXT_CLOD_POS_DIFF_X_) *
               ((posSigns & 1) != 0 ? -1 : 1);
      int dy = (int) reader.ReadCompressedU32(CONTEXT_CLOD_POS_DIFF_Y_) *
               ((posSigns & 2) != 0 ? -1 : 1);
      int dz = (int) reader.ReadCompressedU32(CONTEXT_CLOD_POS_DIFF_Z_) *
               ((posSigns & 4) != 0 ? -1 : 1);
      positions.Add(splitPos + new Vector3(dx, dy, dz) * posInvQuant);

      // New Normals & Normal Index Assignments
      if (maxNormalCount > 0) {
        uint newNormalCount
          = reader.ReadCompressedU32(CONTEXT_CLOD_NUM_NEW_NORMALS_);
        if (newNormalCount > maxNormalCount - normals.Count)
          throw new InvalidDataException($"Mesh '{meshBlock.Name}' adds too many normals at resolution {r}.");

        for (uint i = 0; i < newNormalCount; i++) {
          uint signs = reader.ReadCompressedU8(CONTEXT_CLOD_NORMAL_SIGNS_);
          int nx = (int) reader.ReadCompressedU32(CONTEXT_CLOD_NORMAL_DIFF_X_) *
                   ((signs & 1) != 0 ? -1 : 1);
          int ny = (int) reader.ReadCompressedU32(CONTEXT_CLOD_NORMAL_DIFF_Y_) *
                   ((signs & 2) != 0 ? -1 : 1);
          int nz = (int) reader.ReadCompressedU32(CONTEXT_CLOD_NORMAL_DIFF_Z_) *
                   ((signs & 4) != 0 ? -1 : 1);
          normals.Add(
            Vector3.Normalize(new Vector3(nx, ny, nz) * normalInvQuant));
        }

        for (int f = firstNewFaceIdx; f < faces.Count; f++) {
          for (int c = 0; c < 3; c++)
            faces[f].Vertices[c].NormalIndex
              = (int) reader.ReadDynamicIndex(CONTEXT_CLOD_NORMAL_INDEX_,
                                              normals.Count);
        }

        foreach (var v in movedCorners) {
          if (reader.ReadU32(1) == 0)
            v.NormalIndex
              = (int) reader.ReadDynamicIndex(CONTEXT_CLOD_NORMAL_INDEX_,
                                              normals.Count);
        }
      }
    }

    return new W3dMesh {
      Name = declaration.Name,
      Submeshes = submeshes,
      Positions = positions,
      Normals = normals,
      DiffuseColors = diffuseColors,
      SpecularColors = specularColors,
      Uvs = uvs,
      Faces = faces,
    };
  }
}