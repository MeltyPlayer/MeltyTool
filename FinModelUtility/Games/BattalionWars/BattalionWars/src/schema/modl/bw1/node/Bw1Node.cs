using System.Numerics;

using fin.color;
using fin.schema;
using fin.util.asserts;

using gx;
using gx.displayList;

using modl.schema.modl.common;

using schema.binary;
using schema.binary.attributes;

namespace modl.schema.modl.bw1.node;

/// <summary>
///   Node capability bitflags at <c>NODE+0x02</c> (<c>node+0xE2</c>, 0x801D56F4 / file 0x1D26F4).
/// </summary>
[BitFieldSchema<ushort>(AllowUnusedBits = true)]
public partial struct Bw1NodeFlags : IBinaryConvertible {
  /// <summary>
  ///   0x0001: Runtime draw-group flag set when node has geometry (0x801D59F4 / file 0x1D29F4,
  ///   cleared at 0x801D5C94 / file 0x1D2C94 if 0x801D35E4 / file 0x1D05E4 returns nonzero).
  /// </summary>
  [Bits(1)]
  public partial bool HasGeometry { get; set; }

  /// <summary>0x0002: Observed in BW1 .modl assets.</summary>
  [Bits(1)]
  public partial bool UnknownBit1 { get; set; }

  /// <summary>
  ///   0x0004: Node contains embedded ANIM ("SEQU") keyframes (0x801D5CC4 / file 0x1D2CC4, 0x801C101C / file 0x1BE01C).
  /// </summary>
  [Bits(1)]
  public partial bool HasEmbeddedAnim { get; set; }

  /// <summary>0x0010: Observed in BW1 .modl assets.</summary>
  [PadBits(1)]
  [Bits(1)]
  public partial bool UnknownBit4 { get; set; }

  /// <summary>0x0040: Observed on zero-BBOX locator/attachment nodes.</summary>
  [PadBits(1)]
  [Bits(1)]
  public partial bool IsLocator { get; set; }
}

/// <summary>
///   Flags at +0x00 of each 0x30-byte embedded ANIM ("SEQU") keyframe
///   (evaluated at 0x801C1000..0x801C1658 / file 0x1BE000..0x1BE658 and 0x801FC834 / file 0x1F9834).
/// </summary>
[BitFieldSchema<uint>(AllowUnusedBits = true)]
public partial struct Bw1NodeAnimKeyframeFlags : IBinaryConvertible {
  [Bits(1)]
  public partial bool RotInterp0 { get; set; }

  [Bits(1)]
  public partial bool PosInterp0 { get; set; }

  [Bits(1)]
  public partial bool RotInterp1 { get; set; }

  [Bits(1)]
  public partial bool PosInterp1 { get; set; }

  [Bits(1)]
  public partial bool IsLastKeyframe { get; set; }
}

[BinarySchema]
public sealed partial class Bw1NodeAnimKeyframe : IBinaryConvertible {
  public Bw1NodeAnimKeyframeFlags Flags { get; set; }
  public float TimeSeconds { get; set; }
  public float Unknown0 { get; set; }
  public float Unknown1 { get; set; }
  public Vector4 Rotation { get; set; }
  public Vector4 Position { get; set; }
}

public sealed partial class Bw1Node(int extraLodCount) : IBwNode, IBinaryDeserializable {
  private const uint SHADOW_VOLUME_NODE_ID = 32;

  /// <summary>
  ///   Semantic node/bone identifier (<c>node+0xE0</c>, 0x801D56F0 / file 0x1D26F0), NOT a bitmask:
  ///   used to match nodes to .anim tracks (0x801C9370 / file 0x1C6370), merge hierarchies (0x801D3CA8 / file 0x1D0CA8),
  ///   and query subparts by ID (0x801D4568..0x801D467C / file 0x1D1568..0x1D167C).
  ///   Special IDs: 1, 31 (0x1F), 150 (0x96), 151 (0x97) = collision nodes (0x801D5EA8 / file 0x1D2EA8, 0x800C754C / file 0x0C454C);
  ///   2 and 32 (0x20) = skipped in raycast/collision (0x80011B5C / file 0x00EB5C);
  ///   32 (0x20) = skipped in Node_Render (0x801D4A20 / file 0x1D1A20) and used for shadow volumes (0x801C05CC / file 0x1BD5CC).
  ///   Lookup table at 0x802C2ACC (file 0x2BFAAC) indexed via 0x80018B3C (file 0x015B3C).
  /// </summary>
  public uint NodeId { get; set; }

  public Bw1NodeFlags Flags { get; set; }

  /// <summary>
  ///   LOD 0 SCNT/mesh count (<c>node+0x89</c>, 0x801D56C0 / file 0x1D26C0).
  /// </summary>
  public byte Lod0MeshCount { get; private set; }

  /// <summary>
  ///   +0x08 (u32): Ignored by Node_Load; files store material count or max LOD mesh count.
  /// </summary>
  public uint UnusedHeaderCount { get; private set; }

  // Node_Render (0x801D4A20 / file 0x1D1A20) skips NodeId == 32 (0x20, shadow-volume nodes);
  // 0x801D5E94 / 0x800C754C identify NodeId 1, 31, 150, 151 as collision proxy nodes.
  public bool IsCollision => this.NodeId is 1 or 31 or 150 or 151;

  public bool IsHidden => this.NodeId == SHADOW_VOLUME_NODE_ID || this.IsCollision;

  public BwTransform Transform { get; } = new();

  public BwBoundingSphere BoundingSphere { get; } = new();

  public byte[] ExtraLodMeshCounts { get; private set; } = [];

  public List<uint> LodSectionMeshCounts { get; } = [];

  public List<Bw1NodeAnimKeyframe[]?> EmbeddedAnimSequences { get; } = [];

  public byte[]? ShadowVolumeFacesData { get; private set; }
  public byte[]? ShadowVolumeEdgesData { get; private set; }

  public BwBoundingBox BoundingBox { get; private set; } = new();

  public float Scale { get; set; }

  public List<IBwMaterial> Materials { get; } = [];

  private interface IBwPreMatlSection_;

  [BinarySchema]
  [FixedSize(4)]
  private sealed partial class BwVsclSection_
      : IBwPreMatlSection_, IBinaryDeserializable {
    public float Scale { get; set; }
  }

  [BinarySchema]
  private sealed partial class BwRnodSection_
      : IBwPreMatlSection_, IBinaryDeserializable {
    [ElementCount<int>]
    public Matrix4x4[] Matrices { get; set; } = [];
  }

  [BinarySchema]
  [Endianness(Endianness.LittleEndian)]
  private sealed partial class Bw1PreMatlAndMatl_ : IBinaryDeserializable {
    [Magic("BBOX", ReverseBytes = true)]
    private uint bboxSize_;

    [RScopedSize(nameof(bboxSize_))]
    public BwBoundingBox BoundingBox { get; set; } = new();

    [SwitchOnElements<string>(
        TagCharCount = 4,
        SizeType = IntegerType.UInt32,
        EndTag = "MATL",
        PeekEndTag = true,
        ReverseBytes = true)]
    [SwitchCase("VSCL", typeof(BwVsclSection_))]
    [SwitchCase("RNOD", typeof(BwRnodSection_))]
    public List<IBwPreMatlSection_> PreMatl { get; } = [];

    [Magic("MATL", ReverseBytes = true)]
    private uint matlSize_;

    [RScopedSize(nameof(matlSize_))]
    [RUntilEof]
    public Bw1Material[] Materials { get; private set; } = [];
  }

  public static string GetIdentifier(uint nodeId) => $"Node {nodeId}";

  public string GetIdentifier() => GetIdentifier(this.NodeId);

  public void Read(IBinaryReader br) {
    SectionHeaderUtil.AssertNameAndReadSize(br, "NODE", out var nodeSize);
    var nodeStart = br.Position;
    var expectedNodeEnd = nodeStart + nodeSize;

    br.PushMemberEndianness(Endianness.LittleEndian);

    var headerStart = br.Position;
    var expectedHeaderEnd = headerStart + 0x38;
    {
      // Swap/load at VA 0x801B14D0 (0x1AE4D0), Node_Load 0x801D5610..0x801D5E90 (0x1D2610..0x1D2E90):
      this.NodeId = br.ReadUInt16();
      this.Flags = br.ReadNew<Bw1NodeFlags>();

      // +0x04..+0x0B (u32[2]):
      //   - low byte (+0x04 LE -> node+0x89 @ 0x801D56C0, 0x801D56F8 / 0x1D26C0, 0x1D26F8): LOD 0 mesh / SCNT count.
      //   - +0x08..+0x0B: ignored by Node_Load.
      var lod0AndUnused = br.ReadUInt32();
      this.Lod0MeshCount = (byte) (lod0AndUnused & 0xFF);
      this.UnusedHeaderCount = br.ReadUInt32();

      // +0x0C..+0x17: Position (f32[3] -> node+0x60..0x68 @ 0x801D56FC..0x801D5704 / 0x1D26FC..0x1D2704)
      // +0x18..+0x27: Rotation quaternion (f32[4] -> node+0x50..0x5C @ 0x801D571C..0x801D5728 / 0x1D271C..0x1D2728,
      //               converted via QuaternionToMatrix4x4 @ 0x801AAE30 / 0x1A7E30)
      this.Transform.Read(br);

      // +0x28..+0x37 (f32[4] -> node+0x40..0x4C @ 0x801D570C..0x801D5718 / 0x1D270C..0x1D2718):
      //   Node bounding sphere (center, radius); node+0x4C is passed as collision sphere radius at 0x800C7580 (0x0C4580).
      this.BoundingSphere.Read(br);
    }
    Asserts.Equal(br.Position, expectedHeaderEnd);

    // Byte-swapped via 0x801B1524 (0x1AE524), loaded @ 0x801D572C..0x801D575C (0x1D272C..0x1D275C):
    //   Low byte of each u32 is stored at node+0xA5 + 0x1C*(lod-1) as the SCNT/mesh count for extra LODs 1..extraLodCount;
    //   summed across LODs @ 0x801D5980..0x801D59DC (0x1D2980..0x1D29DC) to allocate 16-byte draw entries
    //   (material uniformity checked @ 0x801D557C / 0x1D257C).
    this.ExtraLodMeshCounts = br.ReadUInt32s(extraLodCount)
                                .Select(v => (byte) (v & 0xFF))
                                .ToArray();

    var preMatlAndMatl = br.ReadNew<Bw1PreMatlAndMatl_>();
    this.BoundingBox = preMatlAndMatl.BoundingBox;
    foreach (var section in preMatlAndMatl.PreMatl) {
      switch (section) {
        case BwVsclSection_ vscl:
          this.Scale = vscl.Scale;
          break;
        case BwRnodSection_ rnod:
          this.RnodMatrices = rnod.Matrices;
          break;
      }
    }

    this.Materials.Clear();
    this.Materials.AddRange(preMatlAndMatl.Materials);

    br.PopEndianness();

    this.LodSectionMeshCounts.Clear();
    this.EmbeddedAnimSequences.Clear();
    this.ShadowVolumeFacesData = null;
    this.ShadowVolumeEdgesData = null;

    string sectionName;
    uint sectionSize;
    var vertexDescriptor = new BattalionWarsVertexDescriptor(0);
    while (br.Position < expectedNodeEnd) {
      SectionHeaderUtil.ReadNameAndSize(br,
                                        out sectionName,
                                        out sectionSize);

      var expectedSectionEnd = br.Position + sectionSize;

      switch (sectionName) {
        case "VUV1":
        case "VUV2":
        case "VUV3":
        case "VUV4": {
          // TODO: Need to keep track of section order
          var uvMapIndex = sectionName[3] - '1';
          this.ReadUvMap_(br, uvMapIndex, sectionSize / (2 * 2));
          break;
        }
        case "VPOS": {
          // TODO: Handle this properly
          // Each new VPOS section seems to correspond to a new LOD mesh, but we only need the first one.
          if (this.Positions.Count > 0) {
            br.Position = expectedNodeEnd;
            goto BreakEarly;
          }

          var vertexPositionSize = 2 * 3;
          Asserts.Equal(0, sectionSize % vertexPositionSize);
          this.ReadPositions_(br, (uint) (sectionSize / vertexPositionSize));
          break;
        }
        case "VNRM": {
          var normalSize = 3;
          Asserts.Equal(0, sectionSize % normalSize);
          this.ReadNormals_(br, (uint) (sectionSize / normalSize));
          break;
        }
        case "VNBT": {
          var nbtSize = 4 * 9;
          Asserts.Equal(0, sectionSize % nbtSize);
          var nbtCount = sectionSize / nbtSize;
          for (var i = 0; i < nbtCount; ++i) {
            this.Normals.Add(new VertexNormal {
                X = br.ReadSingle(), Y = br.ReadSingle(), Z = br.ReadSingle(),
            });
            br.Position += 24;
          }

          break;
        }
        case "XBST": {
          this.ReadOpcodes_(br, sectionSize, vertexDescriptor);
          break;
        }
        case "SCNT": {
          // 0x801D5B48..0x801D5B78 (0x1D2B48..0x1D2B78): 4-byte BE u32 (low byte stored to node+0x89 + 0x1C*lod)
          // specifying how many XBST mesh sections belong to the current LOD level.
          Asserts.Equal(4, (int) sectionSize);
          this.LodSectionMeshCounts.Add(br.ReadUInt32());
          break;
        }
        case "VCOL": {
          const int colorSize = 4;
          Asserts.Equal(0u, sectionSize % colorSize);
          this.ReadColors_(br, sectionSize / colorSize);
          break;
        }
        case "ANIM": {
          // 0x801D5CB4..0x801D5E5C (0x1D2CB4..0x1D2E5C), guarded by Flags.HasEmbeddedAnim:
          br.PushMemberEndianness(Endianness.LittleEndian);
          var sequCount = br.ReadUInt32();
          br.PopEndianness();

          for (var i = 0; i < sequCount; ++i) {
            SectionHeaderUtil.AssertNameAndReadSize(br, "SEQU", out var sequSize);
            if (sequSize == 0) {
              this.EmbeddedAnimSequences.Add(null);
              continue;
            }

            var header = br.ReadUInt32();
            Asserts.Equal(0u, header);
            var keyframeBytes = sequSize - 4;
            const int keyframeSize = 0x30;
            Asserts.Equal(0L, keyframeBytes % keyframeSize);
            this.EmbeddedAnimSequences.Add(
                br.ReadNews<Bw1NodeAnimKeyframe>((int) (keyframeBytes / keyframeSize)));
          }
          break;
        }
        case "FACE": {
          // Stencil shadow-volume faces (0x801D5B7C..0x801D5C1C / 0x1D2B7C..0x1D2C1C),
          // loaded when global shadow flag -29504(r13) != 0 on NodeId == 32 nodes (0x801C045C / 0x1BD45C).
          this.ShadowVolumeFacesData = br.ReadBytes((int) sectionSize);
          break;
        }
        case "EDGE": {
          // Stencil shadow-volume edges (0x801D5C20..0x801D5C54 / 0x1D2C20..0x1D2C54).
          this.ShadowVolumeEdgesData = br.ReadBytes((int) sectionSize);
          break;
        }
        default: throw new NotImplementedException();
      }

      Asserts.Equal(br.Position, expectedSectionEnd);
    }

    BreakEarly: ;
    Asserts.Equal(br.Position, expectedNodeEnd);
  }


  public Matrix4x4[] RnodMatrices { get; set; }


  public VertexUv[][] UvMaps { get; } = new VertexUv[4][];

  private void ReadUvMap_(IBinaryReader br,
                          int uvMapIndex,
                          uint uvCount) {
    var scale = MathF.Pow(2, 11);
    var uvMap = this.UvMaps[uvMapIndex] = new VertexUv[uvCount];
    for (var i = 0; i < uvCount; ++i) {
      uvMap[i] = new VertexUv {
          U = br.ReadInt16() / scale, V = br.ReadInt16() / scale,
      };
    }
  }


  public List<VertexPosition> Positions { get; } = [];

  private void ReadPositions_(IBinaryReader br, uint vertexCount)
    => this.Positions.AddRange(
        br.ReadNews<VertexPosition>((int) vertexCount));


  public List<VertexNormal> Normals { get; } = [];

  private void ReadNormals_(IBinaryReader br, uint vertexCount)
    => this.Normals.AddRange(
        br.ReadNews<VertexNormal>((int) vertexCount));

  public List<IColor> Colors { get; } = [];

  private void ReadColors_(IBinaryReader br, uint colorCount) {
    for (var i = 0; i < colorCount; ++i) {
      var r = br.ReadByte();
      var g = br.ReadByte();
      var b = br.ReadByte();
      var a = br.ReadByte();
      this.Colors.Add(FinColor.FromRgbaBytes(r, g, b, a));
    }
  }

  public List<BwMesh> Meshes { get; } = [];

  private void ReadOpcodes_(IBinaryReader br,
                            uint sectionSize,
                            BattalionWarsVertexDescriptor vertexDescriptor) {
    var start = br.Position;
    var expectedEnd = start + sectionSize;

    var materialIndex = br.ReadUInt32();

    var posMatIdxMap = br.ReadNew<Bw1PosMatIdxMap>();

    var gxDataSize = br.ReadUInt32();
    Asserts.Equal(expectedEnd, br.Position + gxDataSize);

    var triangleStrips = new List<BwTriangleStrip>();
    var mesh = new BwMesh {
        MaterialIndex = materialIndex, TriangleStrips = triangleStrips
    };
    this.Meshes.Add(mesh);

    var gxDisplayListReader = new GxDisplayListReader();
    while (br.Position < expectedEnd) {
      var gxPrimitive = gxDisplayListReader.Read(br, vertexDescriptor);
      if (gxPrimitive == null) {
        continue;
      }

      Asserts.Equal(GxPrimitiveType.GX_TRIANGLE_STRIP, gxPrimitive.PrimitiveType);
      triangleStrips.Add(new BwTriangleStrip {
          VertexAttributeIndicesList
              = gxPrimitive
                .Vertices
                .Select(
                    v => new BwVertexAttributeIndices {
                        PositionIndex = v.PositionIndex,
                        NormalIndex = v.NormalIndex,
                        Color0Index = v.Color0IndexOrValue is { IsT0: true } c0
                            ? c0.AsT0
                            : null,
                        NodeIndex = v.JointIndex != null
                            ? posMatIdxMap[v.JointIndex.Value]
                            : null,
                        TexCoordIndices = [
                            v.TexCoord0Index, 
                            v.TexCoord1Index,
                            v.TexCoord2Index,
                            v.TexCoord3Index,
                            v.TexCoord4Index,
                            v.TexCoord5Index,
                            v.TexCoord6Index,
                            v.TexCoord7Index,
                        ],
                    })
                .ToArray(),
      });
    }

    Asserts.Equal(expectedEnd, br.Position);
  }
}