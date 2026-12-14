using System.Numerics;

using fin.schema;
using fin.util.asserts;

using schema.binary;

using visceral.api;

namespace visceral.schema.geo;

public enum GeoVersion : uint {
  DEAD_SPACE_1 = 0x21,
  DEAD_SPACE_3 = 0x32,
}

public sealed class Geo : IBinaryDeserializable {
  public GeoVersion Version { get; private set; }
  public string ModelName { get; set; }

  public IReadOnlyList<Bone> Bones { get; set; }
  public IReadOnlyList<Mesh> Meshes { get; set; }

  [Unknown]
  public void Read(IBinaryReader br) {
    br.AssertString("MGAE");

    this.Version = (GeoVersion) br.ReadUInt32();
    Asserts.True(this.Version is GeoVersion.DEAD_SPACE_1
                                 or GeoVersion.DEAD_SPACE_3,
                 $"Unsupported MGAE version: 0x{(uint) this.Version:X}");

    br.Position += 4;
    var totalLength = br.ReadUInt32();
    if (this.Version == GeoVersion.DEAD_SPACE_1) {
      Asserts.Equal((uint) br.Length, totalLength);
    }

    br.Position += 0x10;

    this.ModelName = br.ScopedReadNullTerminatedStringAt(br.ReadUInt32());

    br.Position += 0x10;
    var meshCount = br.ReadUInt32();
    var boneCount = br.ReadUInt32();

    var uvBufferInfoCount = br.ReadUInt16();
    var faceBufferInfoCount = br.ReadUInt16();

    br.Position += 0x8;

    var refCount = br.ReadUInt32();
    var refTableOffset = br.ReadUInt32();

    var tableOffset = br.ReadUInt32();
    var unkOffset = br.ReadUInt32();

    br.Position += 8;

    var boneDataOffset = br.ReadUInt32();
    var boneOffset = br.ReadUInt32();
    var uvBufferInfoOffset = br.ReadUInt32();
    var faceBufferInfoOffset = br.ReadUInt32();

    ReadBufferInfos_(br,
                     uvBufferInfoOffset,
                     uvBufferInfoCount,
                     out var nonZeroOffsetBuffers,
                     out var zeroOffsetSkinnedBuffers);

    this.Bones = ReadBones_(br,
                            this.Version,
                            boneDataOffset,
                            boneOffset,
                            boneCount);

    var meshes = new List<Mesh>((int) meshCount);
    for (var i = 0; i < meshCount; i++) {
      var header = ReadMeshHeader_(br,
                                   this.Version,
                                   tableOffset,
                                   i,
                                   nonZeroOffsetBuffers,
                                   zeroOffsetSkinnedBuffers);

      var vertices = ReadVertices_(br, this.Version, header, boneCount);
      ReadUvBuffer_(br, this.Version, header, vertices);
      var faces = ReadFaces_(br, header);

      meshes.Add(new Mesh {
          Name = header.Name,
          MtlbId = header.MtlbId,
          BaseVertexIndex = header.BaseVertexIndex,
          Vertices = vertices,
          Faces = faces,
      });
    }

    this.Meshes = meshes;
  }

  private static void ReadBufferInfos_(
      IBinaryReader br,
      uint uvBufferInfoOffset,
      ushort uvBufferInfoCount,
      out IReadOnlyList<VertexBufferInfo> nonZeroOffsetBuffers,
      out IReadOnlyList<VertexBufferInfo> zeroOffsetSkinnedBuffers) {
    br.Position = uvBufferInfoOffset;

    var nonZero = new List<VertexBufferInfo>();
    var zeroSkinned = new List<VertexBufferInfo>();
    for (var i = 0; i < uvBufferInfoCount; ++i) {
      var length = br.ReadUInt32();
      var count = br.ReadUInt32();
      var stride = br.ReadUInt16();
      var flags = br.ReadUInt16();
      var offset = br.ReadUInt32();

      var info = new VertexBufferInfo(length, count, stride, flags, offset);
      if (offset != 0) {
        nonZero.Add(info);
      } else if ((flags & 0x0100) != 0) {
        zeroSkinned.Add(info);
      }
    }

    nonZeroOffsetBuffers = nonZero;
    zeroOffsetSkinnedBuffers = zeroSkinned;
  }

  private static IReadOnlyList<Bone> ReadBones_(
      IBinaryReader br,
      GeoVersion version,
      uint boneDataOffset,
      uint boneOffset,
      uint boneCount) {
    br.Position = boneDataOffset;
    var bones = new List<Bone>((int) boneCount);

    for (var i = 0; i < boneCount; ++i) {
      string boneName;
      if (version == GeoVersion.DEAD_SPACE_1) {
        boneName = br.ScopedReadNullTerminatedStringAt(br.ReadUInt32());
        br.Position += 8;
      } else {
        var nameHash = br.ReadUInt32();
        boneName = $"0x{nameHash:x8}";
      }

      var someId = br.ReadUInt32();
      var matrix = boneOffset != 0
          ? br.ScopedReadAt(boneOffset + 64L * i, br.ReadMatrix4x4)
          : Matrix4x4.Identity;

      bones.Add(new Bone { Name = boneName, Matrix = matrix, Id = someId });
    }

    return bones;
  }

  private static MeshHeader ReadMeshHeader_(
      IBinaryReader br,
      GeoVersion version,
      uint tableOffset,
      int index,
      IReadOnlyList<VertexBufferInfo> nonZeroOffsetBuffers,
      IReadOnlyList<VertexBufferInfo> zeroOffsetSkinnedBuffers) {
    if (version == GeoVersion.DEAD_SPACE_1) {
      br.Position = tableOffset + 0xA0 * index;

      var meshName = br.ScopedReadNullTerminatedStringAt(br.ReadUInt32());
      br.Position += 8;
      var mtlbId = br.ReadUInt32();

      br.Position += 0x20;
      var polyInfoOffset = br.ReadUInt32();
      br.Position += 0x4;

      var vertOffset = br.ReadUInt32();
      br.Position += 0x4;

      var faceOffset = br.ReadUInt32();
      br.Position += 0x4;

      var boneIdMappingOffset = br.ReadUInt32();
      br.Position += 0x18;

      var uvIndex = br.ReadInt32();

      br.Position = polyInfoOffset;
      var faceCount = br.ReadUInt32();
      br.Position += 4;
      var baseVertexIndex = br.ReadUInt16();
      var vertexCount = br.ReadUInt16();

      return new MeshHeader(
          meshName,
          mtlbId,
          baseVertexIndex,
          vertexCount,
          faceCount,
          vertOffset,
          faceOffset,
          boneIdMappingOffset,
          nonZeroOffsetBuffers[uvIndex],
          VbStride: 20,
          HasBoneWeights: true);
    }

    br.Position = tableOffset + 0xC0 * index;

    var ds3MeshName = br.ScopedReadNullTerminatedStringAt(br.ReadUInt32());
    br.Position += 8;
    var ds3MtlbId = br.ReadUInt32();

    br.Position += 0x10; // bounds vec4
    br.Position += 0x4;  // bounds/poly offset
    br.Position += 0xC;  // flags / stride summary

    var ds3FaceCount = br.ReadUInt32();
    br.Position += 4;    // firstFaceIndex
    var ds3VertexCount = br.ReadUInt16();
    var ds3BaseVertexIndex = br.ReadUInt16();
    br.Position += 8;    // triCount + base/max vertex range

    var ds3BoneIdMappingOffset = br.ReadUInt32();
    br.Position += 0x18; // +0x48..+0x5F
    br.Position += 4;    // +0x60 faceBufferIndex

    var staticVbIndex = br.ReadInt32();
    var skinnedVbIndex = br.ReadInt32();
    var ds3UvIndex = br.ReadInt32();
    br.Position += 0x14; // +0x70..+0x83

    var ds3VertOffset = br.ReadUInt32();
    var ds3FaceOffset = br.ReadUInt32();

    var hasBoneWeights = skinnedVbIndex != -1;
    var vbInfo = hasBoneWeights
        ? zeroOffsetSkinnedBuffers[skinnedVbIndex]
        : nonZeroOffsetBuffers[staticVbIndex];

    return new MeshHeader(
        ds3MeshName,
        ds3MtlbId,
        ds3BaseVertexIndex,
        ds3VertexCount,
        ds3FaceCount,
        ds3VertOffset,
        ds3FaceOffset,
        ds3BoneIdMappingOffset,
        nonZeroOffsetBuffers[ds3UvIndex],
        vbInfo.Stride,
        hasBoneWeights);
  }

  private static List<Vertex> ReadVertices_(
      IBinaryReader br,
      GeoVersion version,
      in MeshHeader header,
      uint boneCount) {
    byte[] allBoneIds = [];
    if (header.HasBoneWeights && header.BoneIdMappingOffset != 0) {
      var readCount = (int) Math.Min(
          2 * boneCount,
          Math.Max(0, br.Length - header.BoneIdMappingOffset));
      allBoneIds = br.ScopedReadAt(header.BoneIdMappingOffset,
                                   () => br.ReadBytes(readCount));
    }

    br.Position = header.VertOffset;
    var vertices = new List<Vertex>(header.VertexCount);
    for (var v = 0; v < header.VertexCount; v++) {
      var position = br.ReadVector3();

      var normal = Vector3.UnitZ;
      var tangent = Vector4.UnitX;
      if (header.VbStride >= 20) {
        var normalInt = br.ReadUInt32();
        var tangentInt = br.ReadUInt32();
        normal = ExtractNormal_(version, normalInt);
        tangent = ExtractTangent_(version, tangentInt);
      }

      byte[] boneIds = [];
      float[] weights = [];
      if (header.HasBoneWeights) {
        boneIds = br.ReadBytes(4)
                    .Select(id => {
                      var mapIndex = 2 * id + 1;
                      return mapIndex < allBoneIds.Length
                          ? allBoneIds[mapIndex]
                          : (byte) 0;
                    })
                    .ToArray();
        weights = br.ReadUNorm16s(4);
      }

      vertices.Add(new Vertex {
          Position = position,
          Normal = normal,
          Tangent = tangent,
          Bones = boneIds,
          Weights = weights,
      });
    }

    return vertices;
  }

  private static void ReadUvBuffer_(
      IBinaryReader br,
      GeoVersion version,
      in MeshHeader header,
      List<Vertex> vertices) {
    var uvInfo = header.UvBufferInfo;
    if (uvInfo.Offset == 0) {
      return;
    }

    // DS3 archives split UV/color buffers into MeshVolatile; guard if omitted.
    var uvEndOffset = uvInfo.Offset +
                      (long) (header.BaseVertexIndex + header.VertexCount) *
                      uvInfo.Stride;
    if (uvEndOffset > br.Length) {
      return;
    }

    var normalsInUvBuffer = header.VbStride < 20;
    for (var u = 0; u < header.VertexCount; ++u) {
      br.Position = uvInfo.Offset + (header.BaseVertexIndex + u) * uvInfo.Stride;

      var vertex = vertices[u];
      if (normalsInUvBuffer && uvInfo.Stride >= 16) {
        if (uvInfo.Stride >= 20) {
          vertex.Color = br.ReadUInt32();
        }

        vertex.Uv = br.ReadVector2();
        if (uvInfo.Stride >= 28) {
          vertex.Uv2 = br.ReadVector2();
        }

        var normalInt = br.ReadUInt32();
        var tangentInt = br.ReadUInt32();
        vertex.Normal = ExtractNormal_(version, normalInt);
        vertex.Tangent = ExtractTangent_(version, tangentInt);
      } else {
        vertex.Uv = br.ReadVector2();
        if (uvInfo.Stride == 12) {
          vertex.Color = br.ReadUInt32();
        } else if (uvInfo.Stride == 20) {
          vertex.Uv2 = br.ReadVector2();
          vertex.Color = br.ReadUInt32();
        }
      }
    }
  }

  private static Vector3 ExtractNormal_(GeoVersion version, uint value)
    => version == GeoVersion.DEAD_SPACE_3
        ? PackedVectorUtil.ExtractUNorm8x4NormalFromUInt32(value)
        : PackedVectorUtil.ExtractNormalFromUInt32(value);

  private static Vector4 ExtractTangent_(GeoVersion version, uint value)
    => version == GeoVersion.DEAD_SPACE_3
        ? PackedVectorUtil.ExtractUNorm8x4TangentFromUInt32(value)
        : PackedVectorUtil.ExtractTangentFromUInt32(value);

  private static List<Face> ReadFaces_(IBinaryReader br, in MeshHeader header) {
    br.Position = header.FaceOffset;
    var faceTriCount = (int) (header.FaceCount / 3);
    var faces = new List<Face>(faceTriCount);
    for (var f = 0; f < faceTriCount; ++f) {
      faces.Add(new Face { Indices = br.ReadUInt16s(3) });
    }
    return faces;
  }

  private readonly record struct VertexBufferInfo(
      uint Length,
      uint Count,
      ushort Stride,
      ushort Flags,
      uint Offset);

  private readonly record struct MeshHeader(
      string Name,
      uint MtlbId,
      ushort BaseVertexIndex,
      ushort VertexCount,
      uint FaceCount,
      uint VertOffset,
      uint FaceOffset,
      uint BoneIdMappingOffset,
      VertexBufferInfo UvBufferInfo,
      ushort VbStride,
      bool HasBoneWeights);

  public sealed class Bone {
    public required string Name { get; init; }
    public required Matrix4x4 Matrix { get; init; }
    public required uint Id { get; init; }
  }

  public sealed class Mesh {
    public required string Name { get; init; }
    public required uint MtlbId { get; init; }
    public required ushort BaseVertexIndex { get; init; }
    public required IReadOnlyList<Vertex> Vertices { get; init; }
    public required IReadOnlyList<Face> Faces { get; init; }
  }

  public sealed class Vertex {
    public required Vector3 Position { get; init; }
    public required Vector3 Normal { get; set; }
    public required Vector4 Tangent { get; set; }
    public Vector2 Uv { get; set; }
    public Vector2? Uv2 { get; set; }
    public uint? Color { get; set; }
    public required IReadOnlyList<byte> Bones { get; init; }
    public required IReadOnlyList<float> Weights { get; init; }
  }

  public sealed class Face {
    public required IReadOnlyList<ushort> Indices { get; init; }
  }
}