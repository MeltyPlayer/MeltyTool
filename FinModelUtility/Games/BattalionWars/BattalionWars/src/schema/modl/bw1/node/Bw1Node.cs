using System.Numerics;

using fin.schema;
using fin.schema.data;
using fin.util.asserts;
using fin.util.strings;

using gx;
using gx.displayList;

using modl.schema.modl.common;

using schema.binary;

namespace modl.schema.modl.bw1.node;

public sealed class Bw1Node(int additionalDataCount) : IBwNode, IBinaryDeserializable {
  /// <summary>
  ///   Semantic node/bone identifier (<c>node+0xE0</c>, 0x801D56F0 / file 0x1D26F0), NOT a bitmask:
  ///   used to match nodes to .anim tracks (0x801C9370 / file 0x1C6370), merge hierarchies (0x801D3CA8 / file 0x1D0CA8),
  ///   and query subparts by ID (0x801D4568..0x801D467C / file 0x1D1568..0x1D167C).
  ///   Special IDs: 1, 31 (0x1F), 150 (0x96), 151 (0x97) = collision nodes (0x801D5EA8 / file 0x1D2EA8, 0x800C754C / file 0x0C454C);
  ///   2 and 32 (0x20) = skipped in raycast/collision (0x80011B5C / file 0x00EB5C);
  ///   32 (0x20) = skipped in main draw (0x801D4A20 / file 0x1D1A20) and used for shadow volumes (0x801C05CC / file 0x1BD5CC).
  /// </summary>
  public uint WeirdId { get; set; }

  // NOTE: BW1's .text contains no (WeirdId & 0x80) check; nodes with IDs >= 0x80 (e.g. 0x86..0x89, 0x96, 0x97, 0x9D)
  // often carry visible XBST meshes alongside collision/subpart roles. Lookup table at 0x802C2ACC (file 0x2BFAAC) via 0x80018B3C (file 0x015B3C).
  public bool IsHidden => (this.WeirdId & 0x80) != 0;

  public BwTransform Transform { get; } = new();

  public AutoStringMagicUInt32SizedSection<BwBoundingBox> BoundingBox { get; } =
    new("BBOX".Reverse());

  BwBoundingBox IBwNode.BoundingBox => this.BoundingBox.Data;

  public float Scale { get; set; }

  public List<IBwMaterial> Materials { get; } = [];

  public static string GetIdentifier(uint weirdId) => $"Node {weirdId}";

  public string GetIdentifier() => GetIdentifier(this.WeirdId);

  public void Read(IBinaryReader br) {
    SectionHeaderUtil.AssertNameAndReadSize(br, "NODE", out var nodeSize);
    var nodeStart = br.Position;
    var expectedNodeEnd = nodeStart + nodeSize;

    br.PushMemberEndianness(Endianness.LittleEndian);

    var headerStart = br.Position;
    var expectedHeaderEnd = headerStart + 0x38;
    {
      // Swap/load at VA 0x801B14D0 (0x1AE4D0), Node_Load 0x801D5610..0x801D5E90 (0x1D2610..0x1D2E90):
      // +0x00 (u16 -> node+0xE0 @ 0x801D56F0 / 0x1D26F0): semantic node/bone ID:
      //   - Used for .anim bone matching (0x801C9370 / 0x1C6370), .modl merging (0x801D3CA8 / 0x1D0CA8),
      //     and subpart lookup predicates (0x801D4568, 0x801D45D4, 0x801D464C / 0x1D1568..0x1D167C).
      //   - 1, 31 (0x1F), 150 (0x96), 151 (0x97): collision shapes (0x801D5EA8..0x801D5EE4 / 0x1D2EA8..0x1D2EE4,
      //     0x800C754C..0x800C765C / 0x0C454C..0x0C465C: 150 uses bounding sphere radius node+0x4C; 151/1/31 use BBOX).
      //   - 2, 32 (0x20): skipped in raycast/collision (0x80011B5C..0x80011B6C / 0x00EB5C..0x00EB6C);
      //     32 (0x20) is also skipped in Node_Render (0x801D4A20 / 0x1D1A20) and marks shadow-volume nodes
      //     (0x801C045C, 0x801C05CC / 0x1BD45C, 0x1BD5CC).
      //   - Lookup table @ 0x802C2ACC (0x2BFAAC) indexed by node+0xE0 in 0x80018B3C (0x015B3C).
      var someMin = br.ReadUInt16();

      // +0x02 (u16 -> node+0xE2 @ 0x801D56F4 / 0x1D26F4): node capability bitflags:
      //   - 0x0001: runtime flag set when node has geometry/draw groups (0x801D59F4 / 0x1D29F4,
      //             cleared @ 0x801D5C94 / 0x1D2C94 if 0x801D35E4 / 0x1D05E4 returns nonzero).
      //   - 0x0004: node has embedded ANIM ("SEQU") keyframes (0x801D5CC4 / 0x1D2CC4, 0x801C101C / 0x1BE01C).
      //   - Observed file flags also include 0x02, 0x10, 0x40 (zero-BBOX locator/attachment nodes).
      var someMax = br.ReadUInt16();

      this.WeirdId = someMin;

      // +0x04..+0x0B (u32[2]):
      //   - unknowns0[0] low byte (+0x04 LE, stored to node+0x89 @ 0x801D56C0, 0x801D56F8 / 0x1D26C0, 0x1D26F8):
      //     LOD 0 mesh / SCNT count. Upper 3 bytes and unknowns0[1] are ignored by Node_Load
      //     (in files, unknowns0[1] typically holds material count or max LOD mesh count).
      var unknowns0 = br.ReadUInt32s(2);

      // +0x0C..+0x17: Position (f32[3] -> node+0x60..0x68 @ 0x801D56FC..0x801D5704 / 0x1D26FC..0x1D2704)
      // +0x18..+0x27: Rotation quaternion (f32[4] -> node+0x50..0x5C @ 0x801D571C..0x801D5728 / 0x1D271C..0x1D2728,
      //               converted via QuaternionToMatrix4x4 @ 0x801AAE30 / 0x1A7E30)
      this.Transform.Read(br);

      // +0x28..+0x37 (f32[4] -> node+0x40..0x4C @ 0x801D570C..0x801D5718 / 0x1D270C..0x1D2718):
      //   Node bounding sphere (center.x, center.y, center.z, radius); node+0x4C is passed as
      //   collision sphere radius at 0x800C7580 (0x0C4580).
      var unknowns1 = br.ReadSingles(4);
    }
    Asserts.Equal(br.Position, expectedHeaderEnd);

    // Byte-swapped via 0x801B1524 (0x1AE524), loaded @ 0x801D572C..0x801D575C (0x1D272C..0x1D275C):
    //   Low byte of each u32 is stored at node+0xA5 + 0x1C*(lod-1) as the SCNT/mesh count for extra
    //   LODs 1..additionalDataCount; summed across LODs @ 0x801D5980..0x801D59DC (0x1D2980..0x1D29DC)
    //   to allocate 16-byte draw entries (material uniformity checked @ 0x801D557C / 0x1D257C).
    var additionalData = br.ReadUInt32s(additionalDataCount);

    this.BoundingBox.Read(br);

    SectionHeaderUtil.ReadNameAndSize(br,
                                      out var sectionName,
                                      out var sectionSize);

    while (sectionName != "MATL") {
      if (sectionName == "VSCL") {
        Asserts.Equal(4, (int) sectionSize);
        this.Scale = br.ReadSingle();
      } else if (sectionName == "RNOD") {
        this.ReadRnod_(br);
      } else {
        throw new NotImplementedException();
      }

      SectionHeaderUtil.ReadNameAndSize(br,
                                        out sectionName,
                                        out sectionSize);
    }

    Asserts.SequenceEqual("MATL", sectionName);

    var materialSize = 0x48;
    Asserts.Equal(0, sectionSize % materialSize);

    this.Materials.Clear();
    for (var i = 0; i < sectionSize / materialSize; ++i) {
      this.Materials.Add(br.ReadNew<Bw1Material>());
    }

    br.PopEndianness();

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
          var lodCount = br.ReadUInt32();
          break;
        }
        case "VCOL": {
          br.Position += sectionSize;
          break;
        }
        case "ANIM": {
          // 0x801D5CB4..0x801D5E5C (0x1D2CB4..0x1D2E5C), guarded by (someMax & 0x0004):
          //   - u32 sequCount (LE), followed by sequCount "SEQU" subchunks ("UQES" = 55 51 45 53 on disk).
          //   - If SEQU size == 0, slot is null; otherwise u32 header (0) + (size - 4) bytes of 48-byte (0x30)
          //     keyframes (memcpy @ 0x801D5DE8 / 0x1D2DE8, evaluated @ 0x801C1000..0x801C1658 / 0x1BE000..0x1BE658
          //     and 0x801C0E9C / 0x1BDE9C):
          //       +0x00 u32 flags (0x01/0x04 rot interp, 0x02/0x08 pos interp, 0x10 last keyframe @ 0x801FC834 / 0x1F9834)
          //       +0x04 f32 time (seconds)
          //       +0x08 f32[2] (unused / padding or ease)
          //       +0x10 f32[4] rotation quaternion (x, y, z, w)
          //       +0x20 f32[4] position vec4 (x, y, z, 1)
          br.Position += sectionSize;
          break;
        }
        case "FACE": {
          // Stencil shadow-volume faces (0x801D5B7C..0x801D5C1C / 0x1D2B7C..0x1D2C1C), loaded alongside
          // "EDGE" (0x801D5C20..0x801D5C54 / 0x1D2C20..0x1D2C54) when global shadow flag -29504(r13) != 0
          // (paired with WeirdId == 32 / 0x20 shadow-volume nodes @ 0x801C045C / 0x1BD45C).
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

  private void ReadRnod_(IBinaryReader br) {
    var size = br.ReadInt32();
    this.RnodMatrices = br.ReadMatrix4x4s(size);
  }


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