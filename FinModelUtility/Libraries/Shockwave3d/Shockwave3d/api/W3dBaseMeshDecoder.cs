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
  public static W3dMesh DecodeMesh(
      MeshDeclarationBlockData declaration,
      MeshBlockData meshBlock)
    => DecodeMesh(declaration, null, [meshBlock]);

  public static W3dMesh DecodeMesh(
      MeshDeclarationBlockData declaration,
      ModelBBlockData? continuationBlock,
      IReadOnlyList<MeshBlockData> meshBlocks,
      string? shadingDescriptionName = null) {
    int numShaders = declaration.MeshData.Length;
    bool hasResUpdates = (declaration.ChainAttributes & 2) != 0;

    float posQ = declaration.PositionInverseQuantizationFactor;
    float uvQ = declaration.TexCoordInverseQuantizationFactor;
    float normQ = declaration.NormalInverseQuantizationFactor;
    float phiQ = declaration.NormalPhiInverseQuantizationFactor;

    var activeShadingDesc =
        (!string.IsNullOrEmpty(shadingDescriptionName)
            ? declaration.ShadingDescriptions.FirstOrDefault(
                d => d.MaterialName == shadingDescriptionName)
            : null) ??
        declaration.ShadingDescriptions.LastOrDefault();

    var submeshes = new W3dSubmeshDesc[numShaders];
    for (int s = 0; s < numShaders; s++) {
      uint attrs = declaration.MeshData[s].VertexAttributes;
      string shaderName =
          activeShadingDesc != null && s < activeShadingDesc.ShaderNames.Length
              ? activeShadingDesc.ShaderNames[s]
              : string.Empty;
      submeshes[s] = new W3dSubmeshDesc {
          ShaderName = shaderName,
          MaterialName = activeShadingDesc?.MaterialName ?? string.Empty,
          ShadingAttributes = attrs,
          TextureLayerCount = (int) ((attrs >> 4) & 0xF),
      };
    }

    // Decode the CLOD resolution delta map (0xFFFFFF47 / MODEL_B).
    var resMap = new uint[numShaders][];
    if (continuationBlock != null) {
      var bs47 = new W3dBitStreamReader(continuationBlock.Data);
      for (int s = 0; s < numShaders; s++) {
        uint count = declaration.MeshData[s].ResolutionCount;
        resMap[s] = new uint[count];
        uint acc = 0;
        for (uint i = 0; i < count; i++) {
          acc += bs47.ReadCompressedU32(1);
          resMap[s][i] = acc;
        }
      }
    } else {
      for (int s = 0; s < numShaders; s++) {
        uint count = declaration.MeshData[s].ResolutionCount;
        resMap[s] = new uint[count];
        for (uint i = 0; i < count; i++) {
          resMap[s][i] = i + 1;
        }
      }
    }

    var sPositions = new List<Vector3>[numShaders];
    var sNormals = new List<Vector3>[numShaders];
    var sUvs = new List<Vector4>[numShaders][];
    var sFaces = new List<uint[]>[numShaders];
    var pendingC3Queue =
        new List<List<(uint faceIdx, byte corner, uint newIdx)>>[numShaders];

    for (int s = 0; s < numShaders; s++) {
      sPositions[s] = [];
      sNormals[s] = [];
      int nTex = submeshes[s].TextureLayerCount;
      sUvs[s] = new List<Vector4>[nTex];
      for (int t = 0; t < nTex; t++) {
        sUvs[s][t] = [];
      }
      sFaces[s] = [];
      pendingC3Queue[s] = [];
    }

    var curResIdx = new uint[numShaders];
    var applyResIdx = new uint[numShaders];
    uint curRes = 0;

    foreach (var meshBlock in meshBlocks) {
      var bs = new W3dBitStreamReader(meshBlock.MeshBytes);
      uint numResInChunk = meshBlock.ResolutionCount;

      for (uint r = 0; r < numResInChunk; r++) {
        curRes++;

        // Match xtra_17 SetResolution(curRes - 1): only apply C3 face-corner
        // updates whose resolution is strictly less than curRes - 1.
        for (int s = 0; s < numShaders; s++) {
          while (applyResIdx[s] < curResIdx[s] &&
                 resMap[s][applyResIdx[s]] < curRes - 1) {
            foreach (var (faceIdx, corner, newIdx) in
                pendingC3Queue[s][(int) applyResIdx[s]]) {
              sFaces[s][(int) faceIdx][corner] = newIdx;
            }
            applyResIdx[s]++;
          }
        }

        for (int s = 0; s < numShaders; s++) {
          if (curResIdx[s] >= resMap[s].Length ||
              resMap[s][curResIdx[s]] > curRes) {
            continue;
          }

          uint c1 = bs.ReadCompressedU32(1);
          uint c3 = bs.ReadCompressedU32(3);
          uint c2 = bs.ReadCompressedU32(2);
          uint c4 = bs.ReadCompressedU32(4);

          var updFaces = new uint[c4];
          uint prevUpd = 0;
          for (uint i = 0; i < c4; i++) {
            uint d = bs.ReadCompressedU32(
                0x400 + (uint) sFaces[s].Count - prevUpd);
            prevUpd += d;
            updFaces[i] = prevUpd;
          }

          uint flags = declaration.MeshData[s].VertexAttributes;
          int nTex = submeshes[s].TextureLayerCount;
          uint basePosCount = (uint) sPositions[s].Count;

          for (uint i = 0; i < c1; i++) {
            int predFace = -1;

            if ((flags & 1) != 0) {
              byte pMode = bs.ReadCompressedU8(6);
              var pPos = Vector3.Zero;
              if (pMode != 4) {
                uint lf = bs.ReadCompressedU32(5);
                predFace = (int) updFaces[lf];
                pPos = sPositions[s][(int) sFaces[s][predFace][pMode]];
              }

              byte sg = bs.ReadCompressedU8(7);
              uint qx = bs.ReadCompressedU32(8);
              uint qy = bs.ReadCompressedU32(8);
              uint qz = bs.ReadCompressedU32(8);

              float px = (sg & 1) != 0 ? pPos.X - qx * posQ : pPos.X + qx * posQ;
              float py = (sg & 2) != 0 ? pPos.Y - qy * posQ : pPos.Y + qy * posQ;
              float pz = (sg & 4) != 0 ? pPos.Z - qz * posQ : pPos.Z + qz * posQ;
              sPositions[s].Add(new Vector3(px, py, pz));
            }

            if ((flags & 2) != 0) {
              byte nMode = bs.ReadCompressedU8(0xA);
              var pNrm = Vector3.UnitZ;
              int nPredFace = predFace;
              if (nMode != 4) {
                uint lf = bs.ReadCompressedU32(9);
                nPredFace = (int) updFaces[lf];
                pNrm = sNormals[s][(int) sFaces[s][nPredFace][nMode]];
              }

              byte sg = bs.ReadCompressedU8(0xB);
              uint qTheta = bs.ReadCompressedU32(0xC);
              double cosD = Math.Min(1.0, (double) (qTheta * normQ));
              double sinD = Math.Sqrt((1.0 - cosD) * (1.0 + cosD));
              int numPhi = (int) (sinD * Math.Acos(0.0) / normQ + 0.5);
              uint qPhi = bs.ReadCompressedU32((uint) (0x401 + numPhi));

              double u = 0;
              double v = 0;
              if (Math.Abs(cosD) < 1.0) {
                double r2 = Math.Sqrt((1.0 - cosD) * (1.0 + cosD));
                double phi = (qPhi * phiQ) / r2;
                u = r2 * Math.Cos(phi);
                v = r2 * Math.Sin(phi);
              }

              if ((sg & 1) != 0) u = -u;
              if ((sg & 2) != 0) v = -v;
              if ((sg & 4) != 0) cosD = -cosD;

              float nx;
              float ny;
              float nz;
              if (Math.Abs(pNrm.Z) >= 1.0f) {
                nx = (float) u;
                ny = (float) v;
                nz = (float) cosD;
              } else {
                double pz = pNrm.Z;
                double px = pNrm.X;
                double py = pNrm.Y;
                double sDen = Math.Sqrt(1.0 - pz * pz);
                double invS = 1.0 / sDen;
                nx = (float) (u * (pz * px * invS) + v * (-py * invS) + cosD * px);
                ny = (float) (u * (pz * py * invS) + v * (px * invS) + cosD * py);
                nz = (float) (u * (-sDen) + cosD * pz);
              }

              var normal = new Vector3(nx, ny, nz);
              float len = normal.Length();
              if (len > 0) {
                normal /= len;
              }
              sNormals[s].Add(normal);
              predFace = nPredFace;
            }

            for (int t = 0; t < nTex; t++) {
              byte tMode = bs.ReadCompressedU8(0xE);
              var pUv = new Vector4(0.5f, 0.5f, 0, 0);
              if (tMode != 4) {
                uint lf = bs.ReadCompressedU32(0xF);
                predFace = (int) updFaces[lf];
              }
              if (tMode != 4 && predFace >= 0) {
                pUv = sUvs[s][t][(int) sFaces[s][predFace][tMode]];
              }

              byte sg = bs.ReadCompressedU8(0x10);
              uint qu = bs.ReadCompressedU32(0x11);
              uint qv = bs.ReadCompressedU32(0x11);
              float fu = (sg & 1) != 0 ? pUv.X - qu * uvQ : pUv.X + qu * uvQ;
              float fv = (sg & 2) != 0 ? pUv.Y - qv * uvQ : pUv.Y + qv * uvQ;
              sUvs[s][t].Add(new Vector4(fu, fv, 0, 0));
            }

            uint boneWeightCount = bs.ReadCompressedU32(0x12);
            for (uint bi = 0; bi < boneWeightCount; bi++) {
              bs.ReadCompressedU32(0x13);
              if (bi > 0) {
                bs.ReadCompressedU32(0x14);
              }
            }
          }

          var pendingC3 = new List<(uint faceIdx, byte corner, uint newIdx)>((int) c3);
          for (uint i = 0; i < c3; i++) {
            uint lf = bs.ReadCompressedU32(0x15);
            byte corner = bs.ReadCompressedU8(0x16);
            uint v17 = bs.ReadCompressedU32(0x17);
            uint newIdx = v17 > 0 ? basePosCount + v17 - 1 : bs.ReadU32();
            byte oldCorner = bs.ReadCompressedU8(0x18);
            if (oldCorner == 3) {
              bs.ReadU32();
            }
            if (corner < 3) {
              pendingC3.Add((updFaces[lf], corner, newIdx));
            }
          }

          for (uint i = 0; i < c2; i++) {
            var corners = new uint[3];
            for (int k = 0; k < 3; k++) {
              byte v19 = bs.ReadCompressedU8(0x19);
              if (v19 == 0) {
                corners[k] = bs.ReadU32();
              } else if (v19 == 1) {
                corners[k] = basePosCount + bs.ReadCompressedU32(0x1A);
              } else if (v19 >= 2 && v19 <= 4) {
                uint lf = bs.ReadCompressedU32(0x1B);
                uint delta = bs.ReadCompressedU32(0x1C);
                corners[k] = sFaces[s][(int) updFaces[lf]][v19 - 2] + delta;
              }
            }

            if (hasResUpdates) {
              bs.ReadCompressedU8(0x1D);
              bs.ReadCompressedU8(0x1E);
              bs.ReadCompressedU8(0x1E);
              bs.ReadCompressedU8(0x1E);
              for (int c = 0; c < 3; c++) {
                byte v1F = bs.ReadCompressedU8(0x1F);
                if (v1F <= 2) {
                  bs.ReadCompressedU32(0x22);
                  bs.ReadCompressedU32(0x23);
                } else if (v1F == 4) {
                  bs.ReadCompressedU32(0x20);
                  bs.ReadCompressedU32(0x400 + (uint) sFaces[s].Count);
                } else if (v1F == 5) {
                  bs.ReadCompressedU32(0x20);
                  bs.ReadCompressedU32(0x21);
                } else {
                  bs.ReadCompressedU32(0x20);
                  bs.ReadCompressedU32(0x24);
                }
              }
            }

            sFaces[s].Add(corners);
          }

          pendingC3Queue[s].Add(pendingC3);
          curResIdx[s]++;
        }
      }
    }

    // Flush remaining pending C3 updates at full resolution.
    for (int s = 0; s < numShaders; s++) {
      while (applyResIdx[s] < curResIdx[s]) {
        foreach (var (faceIdx, corner, newIdx) in
            pendingC3Queue[s][(int) applyResIdx[s]]) {
          sFaces[s][(int) faceIdx][corner] = newIdx;
        }
        applyResIdx[s]++;
      }
    }

    // Flatten per-shader vertex streams and faces into a unified W3dMesh.
    var allPositions = new List<Vector3>();
    var allNormals = new List<Vector3>();
    var allUvs = new List<Vector4>();
    var allFaces = new List<W3dFace>();

    for (int s = 0; s < numShaders; s++) {
      int posBase = allPositions.Count;
      allPositions.AddRange(sPositions[s]);

      int normBase = allNormals.Count;
      allNormals.AddRange(sNormals[s]);

      int nTex = submeshes[s].TextureLayerCount;
      var uvBases = new int[nTex];
      for (int t = 0; t < nTex; t++) {
        uvBases[t] = allUvs.Count;
        allUvs.AddRange(sUvs[s][t]);
      }

      bool hasNormals = sNormals[s].Count > 0;
      foreach (var face in sFaces[s]) {
        var vertices = new W3dVertex[3];
        for (int k = 0; k < 3; k++) {
          uint localIdx = face[k];
          var uvIndices = new int[nTex];
          for (int t = 0; t < nTex; t++) {
            uvIndices[t] = localIdx < sUvs[s][t].Count
                ? uvBases[t] + (int) localIdx
                : -1;
          }

          vertices[k] = new W3dVertex {
              PositionIndex = (uint) (posBase + localIdx),
              NormalIndex = hasNormals && localIdx < sNormals[s].Count
                  ? normBase + (int) localIdx
                  : -1,
              DiffuseColorIndex = -1,
              SpecularColorIndex = -1,
              UvIndices = uvIndices,
          };
        }

        allFaces.Add(new W3dFace {
            ShadingId = (uint) s,
            Vertices = vertices,
        });
      }
    }

    return new W3dMesh {
        Name = declaration.Name,
        Submeshes = submeshes,
        Positions = allPositions,
        Normals = allNormals,
        DiffuseColors = [],
        SpecularColors = [],
        Uvs = allUvs,
        Faces = allFaces,
    };
  }
}