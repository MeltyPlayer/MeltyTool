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
  // Shading Attributes bitmasks (ECMA-363 9.6.1.1.2)
  private const uint MESH_ATTR_DIFFUSE_COLORS = 0x00000001;
  private const uint MESH_ATTR_SPECULAR_COLORS = 0x00000002;
  private const uint MESH_ATTR_EXCLUDE_NORMALS = 0x00000004;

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

  // Progressive CLOD Context IDs (IFXACContext.h)
  private const uint CONTEXT_CLOD_SPLIT_POS_ = 0x00;
  private const uint CONTEXT_CLOD_NUM_NEW_FACES_ = 0x01;
  private const uint CONTEXT_CLOD_ORIENTATION_ = 0x02;
  private const uint CONTEXT_CLOD_THIRD_POS_TYPE_ = 0x03;
  private const uint CONTEXT_CLOD_THIRD_POS_LOCAL_ = 0x04;
  private const uint CONTEXT_CLOD_THIRD_POS_GLOBAL_ = 0x05;

  private const uint CONTEXT_CLOD_MOVE_ = 0x0F;

  private const uint CONTEXT_CLOD_POS_SIGNS_ = 0x14;  // 20
  private const uint CONTEXT_CLOD_POS_DIFF_X_ = 0x15; // 21
  private const uint CONTEXT_CLOD_POS_DIFF_Y_ = 0x16; // 22
  private const uint CONTEXT_CLOD_POS_DIFF_Z_ = 0x17; // 23

  private const uint CONTEXT_CLOD_TEX_COORD_DIFF_U_ = 0x21; // 33
  private const uint CONTEXT_CLOD_TEX_COORD_DIFF_V_ = 0x22; // 34
  private const uint CONTEXT_CLOD_TEX_COORD_DIFF_S_ = 0x23; // 35
  private const uint CONTEXT_CLOD_TEX_COORD_DIFF_T_ = 0x24; // 36

  private const uint CONTEXT_CLOD_NUM_NEW_NORMALS_ = 0x28; // 40
  private const uint CONTEXT_CLOD_NORMAL_SIGNS_ = 0x29;    // 41
  private const uint CONTEXT_CLOD_NORMAL_DIFF_X_ = 0x2A;   // 42
  private const uint CONTEXT_CLOD_NORMAL_DIFF_Y_ = 0x2B;   // 43
  private const uint CONTEXT_CLOD_NORMAL_DIFF_Z_ = 0x2C;   // 44
  private const uint CONTEXT_CLOD_NORMAL_INDEX_ = 0x2D;    // 45
  private const uint CONTEXT_CLOD_NORMAL_KEEP_ = 0x2E;     // 46

  private const uint CONTEXT_CLOD_DIFFUSE_INDEX_ = 0x30;   // 48
  private const uint CONTEXT_CLOD_SPECULAR_INDEX_ = 0x31;  // 49
  private const uint CONTEXT_CLOD_TEX_COORD_INDEX_ = 0x32; // 50
  private const uint CONTEXT_CLOD_DIFFUSE_KEEP_ = 0x33;    // 51
  private const uint CONTEXT_CLOD_SPECULAR_KEEP_ = 0x34;   // 52
  private const uint CONTEXT_CLOD_TEX_COORD_KEEP_ = 0x35;  // 53

  private const uint CONTEXT_CLOD_DIFFUSE_DIFF_R_ = 0x3C; // 60
  private const uint CONTEXT_CLOD_DIFFUSE_DIFF_G_ = 0x3D; // 61
  private const uint CONTEXT_CLOD_DIFFUSE_DIFF_B_ = 0x3E; // 62
  private const uint CONTEXT_CLOD_DIFFUSE_DIFF_A_ = 0x3F; // 63

  private const uint CONTEXT_CLOD_SHADING_ID_ = 0x41; // 65

  private const uint CONTEXT_CLOD_SPECULAR_DIFF_R_ = 0x46; // 70
  private const uint CONTEXT_CLOD_SPECULAR_DIFF_G_ = 0x47; // 71
  private const uint CONTEXT_CLOD_SPECULAR_DIFF_B_ = 0x48; // 72
  private const uint CONTEXT_CLOD_SPECULAR_DIFF_A_ = 0x49; // 73

  private const uint CONTEXT_CLOD_NUM_NEW_DIFFUSE_ = 0x63;    // 99
  private const uint CONTEXT_CLOD_DIFFUSE_SIGNS_ = 0x64;      // 100
  private const uint CONTEXT_CLOD_NUM_NEW_SPECULAR_ = 0x65;   // 101
  private const uint CONTEXT_CLOD_SPECULAR_SIGNS_ = 0x66;     // 102
  private const uint CONTEXT_CLOD_TEX_COORD_SIGNS_ = 0x67;    // 103
  private const uint CONTEXT_CLOD_NUM_NEW_TEX_COORDS_ = 0x7B; // 123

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
    int maxFaceCount = 0;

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
      maxFaceCount += (int) shaderData.FaceCount;
    }

    int startResolution = (int) meshBlock.StartResolution;
    int endResolution = (int) meshBlock.EndResolution;
    int baseFaceCount = (int) meshBlock.BaseFaceCount;

    // Base attribute counts from the MeshBlock header
    int baseNormalCount = (int) meshBlock.BaseNormalCount;
    int baseDiffuseColorCount = (int) 0;
    int baseSpecularColorCount = (int) 0;
    int baseTexCoordCount = (int) meshBlock.BaseTexCoordCount;

    float posInvQuant = declaration.PositionInverseQuantizationFactor;
    float normalInvQuant = declaration.NormalInverseQuantizationFactor;
    float texCoordInvQuant = declaration.TexCoordInverseQuantizationFactor;
    float diffuseColorInvQuant = declaration.DiffuseColorInverseQuantizationFactor;
    float specularColorInvQuant = declaration.SpecularColorInverseQuantizationFactor;

    var reader = new W3dBitStreamReader(meshBlock.MeshBytes);

    var positions = new List<Vector3>(endResolution);
    var normals = new List<Vector3>(maxNormalCount);
    var diffuseColors = new List<Vector4>(maxDiffuseColorCount);
    var specularColors = new List<Vector4>(maxSpecularColorCount);
    var uvs = new List<Vector4>(maxTexCoordCount);
    var faces = new List<W3dFace>(maxFaceCount);

    // Tracks incident face indices for each vertex position index
    var vertexFaces = new List<List<int>>(endResolution);
    for (int i = 0; i < endResolution; i++) {
      vertexFaces.Add(new List<int>());
    }

    // =========================================================================
    // 1. BASE MESH SECTION (0 .. startResolution - 1)
    // =========================================================================

    // 1a. Base Positions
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

    // 1b. Base Normals
    Vector3 prevNormal = Vector3.Zero;
    for (int i = 0; i < baseNormalCount; i++) {
      uint signMask = reader.ReadU32(3);
      int nx = (int) reader.ReadCompressedU32(CONTEXT_BASE_NORMAL_DIFF_X_) *
               ((signMask & 1) != 0 ? -1 : 1);
      int ny = (int) reader.ReadCompressedU32(CONTEXT_BASE_NORMAL_DIFF_Y_) *
               ((signMask & 2) != 0 ? -1 : 1);
      int nz = (int) reader.ReadCompressedU32(CONTEXT_BASE_NORMAL_DIFF_Z_) *
               ((signMask & 4) != 0 ? -1 : 1);

      Vector3 norm = prevNormal + new Vector3(nx, ny, nz) * normalInvQuant;
      normals.Add(norm.LengthSquared() > 1e-12f
                      ? Vector3.Normalize(norm)
                      : Vector3.Zero);
      prevNormal = norm;
    }

    // 1c. Base Diffuse Colors
    Vector4 prevDiffuse = Vector4.Zero;
    for (int i = 0; i < baseDiffuseColorCount; i++) {
      uint signMask = reader.ReadU32(4);
      int dr
          = (int) reader.ReadCompressedU32(CONTEXT_BASE_DIFFUSE_COLOR_DIFF_) *
            ((signMask & 1) != 0 ? -1 : 1);
      int dg
          = (int) reader.ReadCompressedU32(CONTEXT_BASE_DIFFUSE_COLOR_DIFF_) *
            ((signMask & 2) != 0 ? -1 : 1);
      int db
          = (int) reader.ReadCompressedU32(CONTEXT_BASE_DIFFUSE_COLOR_DIFF_) *
            ((signMask & 4) != 0 ? -1 : 1);
      int da
          = (int) reader.ReadCompressedU32(CONTEXT_BASE_DIFFUSE_COLOR_DIFF_) *
            ((signMask & 8) != 0 ? -1 : 1);
      Vector4 col = prevDiffuse + new Vector4(dr, dg, db, da) * diffuseColorInvQuant;
      diffuseColors.Add(col);
      prevDiffuse = col;
    }

    // 1d. Base Specular Colors
    Vector4 prevSpecular = Vector4.Zero;
    for (int i = 0; i < baseSpecularColorCount; i++) {
      uint signMask = reader.ReadU32(4);
      int sr
          = (int) reader.ReadCompressedU32(CONTEXT_BASE_SPECULAR_COLOR_DIFF_) *
            ((signMask & 1) != 0 ? -1 : 1);
      int sg
          = (int) reader.ReadCompressedU32(CONTEXT_BASE_SPECULAR_COLOR_DIFF_) *
            ((signMask & 2) != 0 ? -1 : 1);
      int sb
          = (int) reader.ReadCompressedU32(CONTEXT_BASE_SPECULAR_COLOR_DIFF_) *
            ((signMask & 4) != 0 ? -1 : 1);
      int sa
          = (int) reader.ReadCompressedU32(CONTEXT_BASE_SPECULAR_COLOR_DIFF_) *
            ((signMask & 8) != 0 ? -1 : 1);
      Vector4 col = prevSpecular +
                    new Vector4(sr, sg, sb, sa) * specularColorInvQuant;
      specularColors.Add(col);
      prevSpecular = col;
    }

    // 1e. Base Texture Coordinates (4D: U, V, S, T)
    Vector4 prevUv = Vector4.Zero;
    for (int i = 0; i < baseTexCoordCount; i++) {
      uint signMask = reader.ReadU32(4);
      int du = (int) reader.ReadCompressedU32(CONTEXT_BASE_TEX_COORD_DIFF_U_) *
               ((signMask & 1) != 0 ? -1 : 1);
      int dv = (int) reader.ReadCompressedU32(CONTEXT_BASE_TEX_COORD_DIFF_V_) *
               ((signMask & 2) != 0 ? -1 : 1);
      int ds = (int) reader.ReadCompressedU32(CONTEXT_BASE_TEX_COORD_DIFF_S_) *
               ((signMask & 4) != 0 ? -1 : 1);
      int dt = (int) reader.ReadCompressedU32(CONTEXT_BASE_TEX_COORD_DIFF_T_) *
               ((signMask & 8) != 0 ? -1 : 1);
      Vector4 uv = prevUv + new Vector4(du, dv, ds, dt) * texCoordInvQuant;
      uvs.Add(uv);
      prevUv = uv;
    }

    // 1f. Base Faces
    for (int f = 0; f < baseFaceCount; f++) {
      uint shadingId
          = reader.ReadDynamicIndex(CONTEXT_BASE_SHADING_ID_, submeshes.Length);
      var submesh = submeshes[(int) shadingId];
      bool hasNormals
          = (submesh.ShadingAttributes & MESH_ATTR_EXCLUDE_NORMALS) == 0 &&
            normals.Count > 0;
      bool hasDiffuse
          = (submesh.ShadingAttributes & MESH_ATTR_DIFFUSE_COLORS) != 0 &&
            diffuseColors.Count > 0;
      bool hasSpecular
          = (submesh.ShadingAttributes & MESH_ATTR_SPECULAR_COLORS) != 0 &&
            specularColors.Count > 0;
      int activeTexLayers = uvs.Count > 0 ? submesh.TextureLayerCount : 0;
      var vertices = new W3dVertex[3];
      for (int corner = 0; corner < 3; corner++) {
        uint posIdx
            = reader.ReadDynamicIndex(CONTEXT_BASE_POS_INDEX_, positions.Count);
        int normIdx = hasNormals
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
        for (int layer = 0; layer < activeTexLayers; layer++) {
          uvIndices[layer]
              = (int) reader.ReadDynamicIndex(CONTEXT_BASE_TEX_COORD_INDEX_,
                                              uvs.Count);
        }

        vertices[corner] = new W3dVertex {
            PositionIndex = posIdx,
            NormalIndex = normIdx,
            DiffuseColorIndex = diffIdx,
            SpecularColorIndex = specIdx,
            UvIndices = uvIndices,
        };
      }

      int faceIdx = faces.Count;
      faces.Add(new W3dFace {
          ShadingId = shadingId,
          Vertices = vertices,
      });
      for (int corner = 0; corner < 3; corner++) {
        vertexFaces[(int) vertices[corner].PositionIndex].Add(faceIdx);
      }
    }

    // =========================================================================
    // 2. PROGRESSIVE CLOD RESOLUTION UPDATES (startResolution .. endResolution - 1)
    // =========================================================================
    for (int r = startResolution; r < endResolution; r++) {
      // Split vertex index uses dynamic context over [0 .. r - 1]
      uint splitPosIdx = reader.ReadDynamicIndex(CONTEXT_CLOD_SPLIT_POS_, r);
      Vector3 splitPos = positions[(int) splitPosIdx];
      var incidentFaces = vertexFaces[(int) splitPosIdx];
      // Build ordered local vertex neighborhood & compute attribute predictions around splitPosIdx
      var localNeighbors = new List<uint>();
      var seenNeighbors = new HashSet<uint>();
      Vector3 avgNormal = Vector3.Zero;
      int normalSamples = 0;
      Vector4 avgDiffuse = Vector4.Zero;
      int diffuseSamples = 0;
      Vector4 avgSpecular = Vector4.Zero;
      int specularSamples = 0;
      Vector4 avgUv = Vector4.Zero;
      int uvSamples = 0;
      foreach (int fIdx in incidentFaces) {
        var face = faces[fIdx];
        for (int c = 0; c < 3; c++) {
          var v = face.Vertices[c];
          if (v.PositionIndex != splitPosIdx) {
            if (seenNeighbors.Add(v.PositionIndex)) {
              localNeighbors.Add(v.PositionIndex);
            }
          } else {
            if (v.NormalIndex >= 0) {
              avgNormal += normals[v.NormalIndex];
              normalSamples++;
            }

            if (v.DiffuseColorIndex >= 0) {
              avgDiffuse += diffuseColors[v.DiffuseColorIndex];
              diffuseSamples++;
            }

            if (v.SpecularColorIndex >= 0) {
              avgSpecular += specularColors[v.SpecularColorIndex];
              specularSamples++;
            }

            for (int layer = 0; layer < v.UvIndices.Length; layer++) {
              if (v.UvIndices[layer] >= 0) {
                avgUv += uvs[v.UvIndices[layer]];
                uvSamples++;
              }
            }
          }
        }
      }

      Vector3 predNormal = normalSamples > 0
          ? Vector3.Normalize(avgNormal)
          : Vector3.Zero;
      Vector4 predDiffuse = diffuseSamples > 0
          ? avgDiffuse / diffuseSamples
          : Vector4.Zero;
      Vector4 predSpecular = specularSamples > 0
          ? avgSpecular / specularSamples
          : Vector4.Zero;
      Vector4 predUv = uvSamples > 0 ? avgUv / uvSamples : Vector4.Zero;
      // 2a. New Diffuse Colors
      uint newDiffCount
          = reader.ReadCompressedU16(CONTEXT_CLOD_NUM_NEW_DIFFUSE_);
      if (newDiffCount > maxDiffuseColorCount - diffuseColors.Count)
        throw new InvalidDataException(
            $"Mesh '{meshBlock.Name}' adds {newDiffCount} diffuse colors at resolution {r}, exceeding remaining capacity {maxDiffuseColorCount - diffuseColors.Count}.");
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
        diffuseColors.Add(predDiffuse +
                          new Vector4(dr, dg, db, da) * diffuseColorInvQuant);
      }

      // 2b. New Specular Colors (using dedicated Specular Diff contexts)
      uint newSpecCount
          = reader.ReadCompressedU16(CONTEXT_CLOD_NUM_NEW_SPECULAR_);
      if (newSpecCount > maxSpecularColorCount - specularColors.Count)
        throw new InvalidDataException(
            $"Mesh '{meshBlock.Name}' adds {newSpecCount} specular colors at resolution {r}, exceeding remaining capacity {maxSpecularColorCount - specularColors.Count}.");
      for (uint i = 0; i < newSpecCount; i++) {
        uint signs = reader.ReadCompressedU8(CONTEXT_CLOD_SPECULAR_SIGNS_);
        int sr = (int) reader.ReadCompressedU32(CONTEXT_CLOD_SPECULAR_DIFF_R_) *
                 ((signs & 1) != 0 ? -1 : 1);
        int sg = (int) reader.ReadCompressedU32(CONTEXT_CLOD_SPECULAR_DIFF_G_) *
                 ((signs & 2) != 0 ? -1 : 1);
        int sb = (int) reader.ReadCompressedU32(CONTEXT_CLOD_SPECULAR_DIFF_B_) *
                 ((signs & 4) != 0 ? -1 : 1);
        int sa = (int) reader.ReadCompressedU32(CONTEXT_CLOD_SPECULAR_DIFF_A_) *
                 ((signs & 8) != 0 ? -1 : 1);
        specularColors.Add(predSpecular +
                           new Vector4(sr, sg, sb, sa) * specularColorInvQuant);
      }

      // 2c. New TexCoords (4D: U, V, S, T)
      uint newUvCount
          = reader.ReadCompressedU16(CONTEXT_CLOD_NUM_NEW_TEX_COORDS_);
      if (newUvCount > maxTexCoordCount - uvs.Count)
        throw new InvalidDataException(
            $"Mesh '{meshBlock.Name}' adds {newUvCount} texture coordinates at resolution {r}, exceeding remaining capacity {maxTexCoordCount - uvs.Count}.");
      for (uint i = 0; i < newUvCount; i++) {
        uint signs = reader.ReadCompressedU8(CONTEXT_CLOD_TEX_COORD_SIGNS_);
        int du
            = (int) reader.ReadCompressedU32(CONTEXT_CLOD_TEX_COORD_DIFF_U_) *
              ((signs & 1) != 0 ? -1 : 1);
        int dv
            = (int) reader.ReadCompressedU32(CONTEXT_CLOD_TEX_COORD_DIFF_V_) *
              ((signs & 2) != 0 ? -1 : 1);
        int ds
            = (int) reader.ReadCompressedU32(CONTEXT_CLOD_TEX_COORD_DIFF_S_) *
              ((signs & 4) != 0 ? -1 : 1);
        int dt
            = (int) reader.ReadCompressedU32(CONTEXT_CLOD_TEX_COORD_DIFF_T_) *
              ((signs & 8) != 0 ? -1 : 1);
        uvs.Add(predUv + new Vector4(du, dv, ds, dt) * texCoordInvQuant);
      }

      // 2d. New Faces created by the vertex split
      uint newFaceCount = reader.ReadCompressedU32(CONTEXT_CLOD_NUM_NEW_FACES_);
      if (newFaceCount > maxFaceCount - faces.Count)
        throw new InvalidDataException(
            $"Mesh '{meshBlock.Name}' adds {newFaceCount} faces at resolution {r}, exceeding remaining capacity {maxFaceCount - faces.Count}.");
      int firstNewFaceIdx = faces.Count;
      for (uint f = 0; f < newFaceCount; f++) {
        uint shadingId = reader.ReadCompressedU32(CONTEXT_CLOD_SHADING_ID_);
        if (shadingId >= submeshes.Length)
          throw new InvalidDataException(
              $"Mesh '{meshBlock.Name}' has an invalid shading ID {shadingId} at resolution {r}.");
        var submesh = submeshes[(int) shadingId];
        uint orientation = reader.ReadCompressedU8(CONTEXT_CLOD_ORIENTATION_);
        uint thirdPosType
            = reader.ReadCompressedU8(CONTEXT_CLOD_THIRD_POS_TYPE_);
        uint thirdPosIdx;
        if (thirdPosType == 1) {
          uint localIdx
              = reader.ReadCompressedU32(CONTEXT_CLOD_THIRD_POS_LOCAL_);
          if (localIdx >= localNeighbors.Count)
            throw new InvalidDataException(
                $"Mesh '{meshBlock.Name}' local third position index {localIdx} out of range ({localNeighbors.Count}) at resolution {r}.");
          thirdPosIdx = localNeighbors[(int) localIdx];
        } else if (thirdPosType == 2) {
          thirdPosIdx
              = reader.ReadDynamicIndex(CONTEXT_CLOD_THIRD_POS_GLOBAL_, r);
        } else {
          throw new InvalidDataException(
              $"Mesh '{meshBlock.Name}' has an invalid third-position type {thirdPosType} at resolution {r}.");
        }

        uint[] cornerPositions = orientation switch {
            1 => [splitPosIdx, (uint) r, thirdPosIdx],
            2 => [(uint) r, splitPosIdx, thirdPosIdx],
            _ => throw new InvalidDataException(
                $"Mesh '{meshBlock.Name}' has an invalid face orientation {orientation} at resolution {r}.")
        };
        bool hasDiffuse
            = (submesh.ShadingAttributes & MESH_ATTR_DIFFUSE_COLORS) != 0 &&
              diffuseColors.Count > 0;
        bool hasSpecular
            = (submesh.ShadingAttributes & MESH_ATTR_SPECULAR_COLORS) != 0 &&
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
          for (int layer = 0; layer < activeTexLayers; layer++) {
            uvIndices[layer]
                = (int) reader.ReadDynamicIndex(CONTEXT_CLOD_TEX_COORD_INDEX_,
                                                uvs.Count);
          }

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

      // 2e. Update existing faces attached to splitPosIdx (Stay vs. Move to vertex r)
      var movedFaces = new List<int>();
      var splitCornerCandidates
          = new List<(W3dVertex Vertex, bool HasNormals)>();
      for (int i = 0; i < incidentFaces.Count; i++) {
        int fIdx = incidentFaces[i];
        var face = faces[fIdx];
        var submesh = submeshes[(int) face.ShadingId];
        bool hasNormals = maxNormalCount > 0 && normals.Count > 0;
        bool hasDiffuse = maxDiffuseColorCount > 0 && diffuseColors.Count > 0;
        bool hasSpecular = maxSpecularColorCount > 0 && specularColors.Count > 0;
        int activeTexLayers = uvs.Count > 0 ? submesh.TextureLayerCount : 0;
        for (int c = 0; c < 3; c++) {
          var v = face.Vertices[c];
          if (v.PositionIndex != splitPosIdx)
            continue;
          // Adaptive context used for Stay (0) vs Move (1)
          uint move = reader.ReadCompressedU8(CONTEXT_CLOD_MOVE_);
          if (move == 1) {
            v.PositionIndex = (uint) r;
            movedFaces.Add(fIdx);
          }

          splitCornerCandidates.Add((v, hasNormals));
          if (hasDiffuse &&
              reader.ReadCompressedU8(CONTEXT_CLOD_DIFFUSE_KEEP_) == 0) {
            v.DiffuseColorIndex
                = (int) reader.ReadDynamicIndex(CONTEXT_CLOD_DIFFUSE_INDEX_,
                                                diffuseColors.Count);
          }

          if (hasSpecular &&
              reader.ReadCompressedU8(CONTEXT_CLOD_SPECULAR_KEEP_) == 0) {
            v.SpecularColorIndex
                = (int) reader.ReadDynamicIndex(CONTEXT_CLOD_SPECULAR_INDEX_,
                                                specularColors.Count);
          }

          for (int layer = 0; layer < activeTexLayers; layer++) {
            if (reader.ReadCompressedU8(CONTEXT_CLOD_TEX_COORD_KEEP_) == 0) {
              v.UvIndices[layer]
                  = (int) reader.ReadDynamicIndex(
                      CONTEXT_CLOD_TEX_COORD_INDEX_,
                      uvs.Count);
            }
          }
        }
      }

      // Update vertex-to-face adjacency lists for moved faces and newly created faces
      if (movedFaces.Count > 0) {
        var movedSet = new HashSet<int>(movedFaces);
        incidentFaces.RemoveAll(fIdx => movedSet.Contains(fIdx));
        vertexFaces[r].AddRange(movedFaces);
      }

      for (int fIdx = firstNewFaceIdx; fIdx < faces.Count; fIdx++) {
        var newFace = faces[fIdx];
        for (int c = 0; c < 3; c++) {
          vertexFaces[(int) newFace.Vertices[c].PositionIndex].Add(fIdx);
        }
      }

      // 2f. New Vertex Position (predicted from splitPos)
      uint posSigns = reader.ReadCompressedU8(CONTEXT_CLOD_POS_SIGNS_);
      int dx = (int) reader.ReadCompressedU32(CONTEXT_CLOD_POS_DIFF_X_) *
               ((posSigns & 1) != 0 ? -1 : 1);
      int dy = (int) reader.ReadCompressedU32(CONTEXT_CLOD_POS_DIFF_Y_) *
               ((posSigns & 2) != 0 ? -1 : 1);
      int dz = (int) reader.ReadCompressedU32(CONTEXT_CLOD_POS_DIFF_Z_) *
               ((posSigns & 4) != 0 ? -1 : 1);
      positions.Add(splitPos + new Vector3(dx, dy, dz) * posInvQuant);
      // 2g. New Normals & Normal Index Assignments
      uint newNormalCount
          = reader.ReadCompressedU32(CONTEXT_CLOD_NUM_NEW_NORMALS_);
      if (newNormalCount > maxNormalCount - normals.Count)
        throw new InvalidDataException(
            $"Mesh '{meshBlock.Name}' adds {newNormalCount} normals at resolution {r}, exceeding remaining capacity {maxNormalCount - normals.Count}.");
      for (uint i = 0; i < newNormalCount; i++) {
        uint signs = reader.ReadCompressedU8(CONTEXT_CLOD_NORMAL_SIGNS_);
        int nx = (int) reader.ReadCompressedU32(CONTEXT_CLOD_NORMAL_DIFF_X_) *
                 ((signs & 1) != 0 ? -1 : 1);
        int ny = (int) reader.ReadCompressedU32(CONTEXT_CLOD_NORMAL_DIFF_Y_) *
                 ((signs & 2) != 0 ? -1 : 1);
        int nz = (int) reader.ReadCompressedU32(CONTEXT_CLOD_NORMAL_DIFF_Z_) *
                 ((signs & 4) != 0 ? -1 : 1);
        Vector3 norm = predNormal + new Vector3(nx, ny, nz) * normalInvQuant;
        normals.Add(norm.LengthSquared() > 1e-12f
                        ? Vector3.Normalize(norm)
                        : Vector3.Zero);
      }

      if (maxNormalCount > 0) {
        // Assign normals to all 3 corners of newly created faces
        for (int f = firstNewFaceIdx; f < faces.Count; f++) {
          var submesh = submeshes[(int) faces[f].ShadingId];
          if ((submesh.ShadingAttributes & MESH_ATTR_EXCLUDE_NORMALS) != 0)
            continue;
          for (int c = 0; c < 3; c++) {
            faces[f].Vertices[c].NormalIndex
                = (int) reader.ReadDynamicIndex(CONTEXT_CLOD_NORMAL_INDEX_,
                                                normals.Count);
          }
        }

        // Update normals on both moved and staying corners of existing split faces
        foreach (var (vertex, hasNormals) in splitCornerCandidates) {
          if (!hasNormals)
            continue;
          if (reader.ReadCompressedU8(CONTEXT_CLOD_NORMAL_KEEP_) == 0) {
            vertex.NormalIndex
                = (int) reader.ReadDynamicIndex(CONTEXT_CLOD_NORMAL_INDEX_,
                                                normals.Count);
          }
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