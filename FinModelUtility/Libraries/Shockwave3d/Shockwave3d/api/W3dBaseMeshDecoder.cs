using System.Numerics;


namespace shockwave3d.api;

public static class W3dBaseMeshDecoder {
  // Standard IFX / W3D Arithmetic Context IDs for Base Mesh Continuation
  private const uint ContextBasePositionDiffSigns = 0x01;
  private const uint ContextBasePositionDiffX = 0x02;
  private const uint ContextBasePositionDiffY = 0x03;
  private const uint ContextBasePositionDiffZ = 0x04;

  private const uint ContextBaseNormalDiffSigns = 0x05;
  private const uint ContextBaseNormalDiffX = 0x06;
  private const uint ContextBaseNormalDiffY = 0x07;
  private const uint ContextBaseNormalDiffZ = 0x08;

  private const uint ContextBaseDiffuseColorDiffSigns  = 0x09;
  private const uint ContextBaseDiffuseColorDiffR      = 0x0A;
  private const uint ContextBaseDiffuseColorDiffG      = 0x0A; // R, G, B, A share the channel context in IFX
  private const uint ContextBaseDiffuseColorDiffB      = 0x0A;
  private const uint ContextBaseDiffuseColorDiffA      = 0x0A;

  private const uint ContextBaseSpecularColorDiffSigns = 0x0B;
  private const uint ContextBaseSpecularColorDiffR     = 0x0C;
  private const uint ContextBaseSpecularColorDiffG     = 0x0C;
  private const uint ContextBaseSpecularColorDiffB     = 0x0C;
  private const uint ContextBaseSpecularColorDiffA     = 0x0C;

  private const uint ContextBaseDiffuseColorIndex      = 0x15;
  private const uint ContextBaseSpecularColorIndex     = 0x16;

  private const uint ContextBaseTexCoordDiffSigns = 0x0D;
  private const uint ContextBaseTexCoordDiffU = 0x0E;
  private const uint ContextBaseTexCoordDiffV = 0x0F;

  private const uint ContextBaseShadingId = 0x12;
  private const uint ContextBasePosIndex = 0x13;
  private const uint ContextBaseNormalIndex = 0x14;
  private const uint ContextBaseTexCoordIndex = 0x17;

  public static void DecodeBaseMesh(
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
      uint signMask = reader.ReadCompressedU32(ContextBasePositionDiffSigns);
      int dx = (int) reader.ReadCompressedU32(ContextBasePositionDiffX) *
               ((signMask & 1) != 0 ? -1 : 1);
      int dy = (int) reader.ReadCompressedU32(ContextBasePositionDiffY) *
               ((signMask & 2) != 0 ? -1 : 1);
      int dz = (int) reader.ReadCompressedU32(ContextBasePositionDiffZ) *
               ((signMask & 4) != 0 ? -1 : 1);

      Vector3 pos = prevPos + new Vector3(dx, dy, dz) * posInvQuant;
      positions[i] = pos;
      prevPos = pos;
    }

    // 2. Decode Base Normals
    var normals = new Vector3[baseNormalCount];
    Vector3 prevNormal = Vector3.Zero;

    for (int i = 0; i < baseNormalCount; i++) {
      uint signMask = reader.ReadCompressedU32(ContextBaseNormalDiffSigns);
      int nx = (int) reader.ReadCompressedU32(ContextBaseNormalDiffX) *
               ((signMask & 1) != 0 ? -1 : 1);
      int ny = (int) reader.ReadCompressedU32(ContextBaseNormalDiffY) *
               ((signMask & 2) != 0 ? -1 : 1);
      int nz = (int) reader.ReadCompressedU32(ContextBaseNormalDiffZ) *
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
      uint signMask = reader.ReadCompressedU32(ContextBaseDiffuseColorDiffSigns); // 4-bit mask (R=1, G=2, B=4, A=8)
      int dr = (int)reader.ReadCompressedU32(ContextBaseDiffuseColorDiffR) * ((signMask & 1) != 0 ? -1 : 1);
      int dg = (int)reader.ReadCompressedU32(ContextBaseDiffuseColorDiffG) * ((signMask & 2) != 0 ? -1 : 1);
      int db = (int)reader.ReadCompressedU32(ContextBaseDiffuseColorDiffB) * ((signMask & 4) != 0 ? -1 : 1);
      int da = (int)reader.ReadCompressedU32(ContextBaseDiffuseColorDiffA) * ((signMask & 8) != 0 ? -1 : 1);

      Vector4 color = prevDiffuse + new Vector4(dr, dg, db, da) * diffuseColorInvQuant;
      diffuseColors[i] = color;
      prevDiffuse = color;
    }

    // 4. Decode Base Specular Colors
    var specularColors = new Vector4[baseSpecularColorCount];
    Vector4 prevSpecular = Vector4.Zero;

    for (int i = 0; i < baseSpecularColorCount; i++)
    {
      uint signMask = reader.ReadCompressedU32(ContextBaseSpecularColorDiffSigns); // 4-bit mask (R=1, G=2, B=4, A=8)
      int sr = (int)reader.ReadCompressedU32(ContextBaseSpecularColorDiffR) * ((signMask & 1) != 0 ? -1 : 1);
      int sg = (int)reader.ReadCompressedU32(ContextBaseSpecularColorDiffG) * ((signMask & 2) != 0 ? -1 : 1);
      int sb = (int)reader.ReadCompressedU32(ContextBaseSpecularColorDiffB) * ((signMask & 4) != 0 ? -1 : 1);
      int sa = (int)reader.ReadCompressedU32(ContextBaseSpecularColorDiffA) * ((signMask & 8) != 0 ? -1 : 1);

      Vector4 color = prevSpecular + new Vector4(sr, sg, sb, sa) * specularColorInvQuant;
      specularColors[i] = color;
      prevSpecular = color;
    }

    // 3. Decode Base TexCoords (UVs)
    var uvs = new Vector2[baseTexCoordCount];
    Vector2 prevUv = Vector2.Zero;

    for (int i = 0; i < baseTexCoordCount; i++) {
      uint signMask = reader.ReadCompressedU32(ContextBaseTexCoordDiffSigns);
      int du = (int) reader.ReadCompressedU32(ContextBaseTexCoordDiffU) *
               ((signMask & 1) != 0 ? -1 : 1);
      int dv = (int) reader.ReadCompressedU32(ContextBaseTexCoordDiffV) *
               ((signMask & 2) != 0 ? -1 : 1);

      Vector2 uv = prevUv + new Vector2(du, dv) * texCoordInvQuant;
      uvs[i] = uv;
      prevUv = uv;
    }

    // 4. Decode Base Faces (2 triangles for your quad)
    for (int f = 0; f < faceCount; f++) {
      uint shadingId = reader.ReadCompressedU32(ContextBaseShadingId);
      bool hasDiffuse  = (shadingAttributes & 0x01) != 0 && baseDiffuseColorCount > 0;
      bool hasSpecular = (shadingAttributes & 0x02) != 0 && baseSpecularColorCount > 0;

      for (int corner = 0; corner < 3; corner++) {
        uint posIdx = reader.ReadCompressedU32(ContextBasePosIndex);
        uint normIdx = baseNormalCount > 0
            ? reader.ReadCompressedU32(ContextBaseNormalIndex)
            : 0;
        uint diffIdx = hasDiffuse
            ? reader.ReadCompressedU32(ContextBaseDiffuseColorIndex)
            : 0;
        uint specIdx = hasSpecular
            ? reader.ReadCompressedU32(ContextBaseSpecularColorIndex)
            : 0;
        uint uvIdx = baseTexCoordCount > 0
            ? reader.ReadCompressedU32(ContextBaseTexCoordIndex)
            : 0;
      }
    }
  }
}