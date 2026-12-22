using System.Numerics;

using fin.io;
using fin.math;
using fin.schema;

using level5.decompression;

using schema.binary;
using schema.binary.attributes;

namespace level5.schema;

public sealed partial class Prm {
  public string Name { get; private set; }

  public uint NodeNameHash { get; private set; }
  public uint MaterialNameHash { get; private set; }
  public uint ShaderProgramHash { get; private set; }
  public uint PartNameHash { get; private set; }
  public uint[] AnimationReferenceHashes { get; private set; }

  public string MaterialName { get; private set; }

  private uint[] nodeTable_;

  public List<uint> Triangles { get; set; }
  public List<GenericVertex> Vertices { get; set; }

  public Prm(IReadOnlyStandaloneFile prmFile) {
    using var r = prmFile.OpenReadAsBinary(Endianness.LittleEndian);
    this.Open(r);
  }

  public void Open(IBinaryReader r) {
    var header = r.ReadNew<PrmHeader_>();

    this.nodeTable_ = header.NodeTable;
    this.Name = header.Name;
    this.MaterialName = header.MaterialName;

    this.Triangles = this.ParseIndexBuffer_(header.Section.PolygonVertexIndexBuffer);
    this.Vertices = this.ParseBuffer_(header.Section.PolygonVertexBuffer);

    this.AnimationReferenceHashes = header.AnimationReferenceHashes;
    this.NodeNameHash = this.AnimationReferenceHashes[0];
    this.MaterialNameHash = this.AnimationReferenceHashes[1];
    this.ShaderProgramHash = this.AnimationReferenceHashes[2];
    this.PartNameHash = this.AnimationReferenceHashes[3];
  }

  [BinarySchema]
  private sealed partial class PrmHeader_ : IBinaryDeserializable {
    [Magic("XMPR")]
    public uint PrmOffset { get; private set; }

    /// <summary>
    ///   Byte size of the <c>XPRM</c> section starting at
    ///   <see cref="PrmOffset"/>.
    /// </summary>
    private uint prmSectionSize_;

    /// <summary>
    ///   Offset to the 60-byte footer containing 4 CRC32 animation hashes at
    ///   +0x00..+0x0F followed by flags/counts and 6 bounding AABB floats at
    ///   +0x18..+0x2F.
    /// </summary>
    public uint PrmHashesOffset { get; private set; }

    [RAtPointer(nameof(PrmOffset))]
    public XprmSection_ Section { get; } = new();

    [SkipToPosition(0x28)]
    private uint noOffset_;

    private int noSizeBytes_;

    [Ignore]
    private int NodeTableCount_ => this.noSizeBytes_ / 4 + 1;

    [RAtPointer(nameof(noOffset_))]
    [RElementCount(nameof(NodeTableCount_))]
    public uint[] NodeTable { get; private set; }

    [SkipToPosition(0x30)]
    private uint nameOffset_;

    private uint nameLength_;

    [RAtPointer(nameof(nameOffset_))]
    [RCharCount(nameof(nameLength_))]
    public string Name { get; private set; }

    private uint mtlNameOffset_;
    private uint mtlNameLength_;

    [RAtPointer(nameof(mtlNameOffset_))]
    [RCharCount(nameof(mtlNameLength_))]
    public string MaterialName { get; private set; }

    [RAtPointer(nameof(PrmHashesOffset))]
    [ElementCount(4)]
    public uint[] AnimationReferenceHashes { get; private set; }
  }

  [BinarySchema]
  [BasePositionScope]
  private sealed partial class XprmSection_ : IBinaryDeserializable {
    [Magic("XPRM")]
    private uint pvbOffset_;

    private int pvbSize_;

    [RAtPointer(nameof(pvbOffset_))]
    [RElementCount(nameof(pvbSize_))]
    public byte[] PolygonVertexBuffer { get; private set; }

    private uint pviOffset_;
    private int pviSize_;

    [RAtPointer(nameof(pviOffset_))]
    [RElementCount(nameof(pviSize_))]
    public byte[] PolygonVertexIndexBuffer { get; private set; }
  }


  private List<uint> ParseIndexBuffer_(byte[] buffer) {
    using var headerBr = new SchemaBinaryReader(new MemoryStream(buffer),
                                                Endianness.LittleEndian);
    var header = headerBr.ReadNew<PrmIndexSection_>();
    var primitiveType = header.PrimitiveType;
    var faceCount = header.FaceCount;
    buffer = header.DecompressedIndices;

    List<uint> indices = [];
    var endianness = Endianness.LittleEndian;

    if (primitiveType != 2 && primitiveType != 0)
      throw new NotSupportedException("Primitve Type no implemented");

    if (primitiveType == 0)
      using (var br = new SchemaBinaryReader(new MemoryStream(buffer),
                                             endianness)) {
        br.Position = 0;
        for (int i = 0; i < faceCount / 2; i++)
          indices.Add(br.ReadUInt16());
      }

    if (primitiveType == 2)
      using (var br = new SchemaBinaryReader(new MemoryStream(buffer),
                                             endianness)) {
        //Console.WriteLine(PrimitiveType + " " + FaceCount + " " + r.BaseStream.Length / 2);
        br.Position = 0;
        int f1 = br.ReadInt16();
        int f2 = br.ReadInt16();
        int f3;
        int dir = -1;
        int startdir = -1;
        for (int i = 0; i < faceCount - 2; i++) {
          if (br.Position + 2 > br.Length)
            break;
          //if (r.Position + 2 > r.Length)
          //    break;
          f3 = br.ReadInt16();
          if (f3 == 0xFFFF || f3 == -1) {
            f1 = br.ReadInt16();
            f2 = br.ReadInt16();
            dir = startdir;
          } else {
            dir *= -1;
            if (f1 != f2 && f2 != f3 && f3 != f1) {
              /*if (f1 > vCount || f2 > vCount || f3 > vCount)
               {
                   f1 = 0;
               }*/
              if (dir > 0) {
                indices.Add((uint) f1);
                indices.Add((uint) f2);
                indices.Add((uint) f3);
              } else {
                indices.Add((uint) f1);
                indices.Add((uint) f3);
                indices.Add((uint) f2);
              }
            }

            f1 = f2;
            f2 = f3;
          }
        }
      }

    return indices;
  }

  private List<GenericVertex> ParseBuffer_(byte[] buffer) {
    List<GenericVertex> vertices = [];
    var endianness = Endianness.LittleEndian;

    using var sectionBr = new SchemaBinaryReader(new MemoryStream(buffer),
                                                 endianness);
    var section = sectionBr.ReadNew<PrmBufferSection_>();
    var stride = section.Stride;
    var vertexCount = section.VertexCount;
    buffer = section.VertexBytes;

    int[] aCount = new int[10];
    int[] aOffset = new int[10];
    int[] aSize = new int[10];
    int[] aType = new int[10];
    for (int i = 0; i < 10; i++) {
      var attr = section.Attributes[i];
      aCount[i] = attr.Count;
      aOffset[i] = attr.Offset;
      aSize[i] = attr.Size;
      aType[i] = attr.Type;

      if (aCount[i] > 0 &&
          i != 0 &&
          i != 1 &&
          i != 2 &&
          i != 4 &&
          i != 7 &&
          i != 8 &&
          i != 9) {
        Console.WriteLine(i +
                          " " +
                          aCount[i] +
                          " " +
                          aOffset[i] +
                          " " +
                          aSize[i] +
                          " " +
                          aType[i]);
      }
    }

    using (var br = new SchemaBinaryReader(new MemoryStream(buffer),
                                           endianness)) {
      for (int i = 0; i < vertexCount; i++) {
        GenericVertex vert = new GenericVertex();
        vert.Clr = new Vector4(1, 1, 1, 1);
        for (int j = 0; j < 10; j++) {
          br.Position = (uint) (i * stride + aOffset[j]);
          switch (j) {
            case 0: //Position
              vert.Pos = this.ReadAttribute(br, aType[j], aCount[j]).Xyz();
              break;
            case 1: // Color (v1 in PICA shaders; v9 is silhouette/rim weight)
              // ExeFS VA 0x002495EC (file 0x1595EC): type & 2 is per-vertex buffer data,
              // whereas type == 1 is a fixed PICA attribute (absent from the vertex buffer).
              if (aType[j] == 2 && aCount[j] > 0) {
                vert.Clr = this.ReadAttribute(br, aType[j], aCount[j]);
              }
              break;
            case 2: //Normal
              vert.Nrm = this.ReadAttribute(br, aType[j], aCount[j]).Xyz();
              break;
            case 4: //Uv0
              vert.Uv0 = this.ReadAttribute(br, aType[j], aCount[j]).Xy();
              break;
            case 7: //Bone Weight
              vert.Weights = this.ReadAttribute(br, aType[j], aCount[j]);
              break;
            case 8: //Bone Index
              Vector4 vn = this.ReadAttribute(br, aType[j], aCount[j]);
              if (this.nodeTable_.Length > 0 && this.nodeTable_.Length != 1)
                vert.Bones = [
                    this.nodeTable_[(int) vn.X], this.nodeTable_[(int) vn.Y],
                    this.nodeTable_[(int) vn.Z], this.nodeTable_[(int) vn.W]
                ];
              break;
            case 9: // Silhouette / rim weight (v9 in SHD000 DVLE[7])
              break;
          }
        }

        vertices.Add(vert);
      }
    }

    //
    return vertices;
  }

  public Vector4 ReadAttribute(IBinaryReader f, int type, int count) {
    Vector4 o = new Vector4();
    switch (type) {
      case 0: //nothing
        break;
      case 1: //Vec3
        break;
      case 2: //Vec4
        if (count > 0 && f.Position + 4 < f.Length)
          o.X = f.ReadSingle();
        if (count > 1 && f.Position + 4 < f.Length)
          o.Y = f.ReadSingle();
        if (count > 2 && f.Position + 4 < f.Length)
          o.Z = f.ReadSingle();
        if (count > 3 && f.Position + 4 < f.Length)
          o.W = f.ReadSingle();
        break;
      default:
        throw new Exception("Unknown Type 0x" +
                            type.ToString("x") +
                            " " +
                            f.ReadInt32().ToString("X") +
                            f.ReadInt32().ToString("X"));
    }

    return o;
  }

  [BinarySchema]
  private sealed partial class PrmIndexSection_ : IBinaryDeserializable {
    [SkipToPosition(4)]
    public short PrimitiveType { get; private set; }

    public ushort FaceOffset { get; private set; }
    public int FaceCount { get; private set; }

    [RAtPointer(nameof(FaceOffset))]
    [StreamTransform<Level5DecompressTransform>]
    [RUntilEof]
    public byte[] DecompressedIndices { get; private set; } = [];
  }

  [BinarySchema]
  private sealed partial class PrmAttribute_ : IBinaryDeserializable {
    public byte Count { get; private set; }
    public byte Offset { get; private set; }
    public byte Size { get; private set; }
    public byte Type { get; private set; }
  }

  [BinarySchema]
  private sealed partial class PrmBufferSection_ : IBinaryDeserializable {
    [SkipToPosition(4)]
    private ushort attOffset_;

    /// <summary>
    ///   Byte size of the compressed vertex attribute table at
    ///   <see cref="attOffset_"/>.
    /// </summary>
    private short compressedAttributesLength_;

    private ushort verOffset_;
    public short Stride { get; private set; }
    public int VertexCount { get; private set; }

    [RAtPointer(nameof(attOffset_))]
    [RScopedSize(nameof(compressedAttributesLength_))]
    [StreamTransform<Level5DecompressTransform>]
    [ElementCount(10)]
    public PrmAttribute_[] Attributes { get; private set; } = [];

    [RAtPointer(nameof(verOffset_))]
    [StreamTransform<Level5DecompressTransform>]
    [RUntilEof]
    public byte[] VertexBytes { get; private set; } = [];
  }
}

public sealed class GenericVertex {
  public Vector3 Pos { get; set; }
  public Vector3 Nrm { get; set; }
  public Vector2 Uv0 { get; set; }
  public Vector4 Weights { get; set; }
  public Vector4 Clr { get; set; }
  public uint[]? Bones { get; set; }
}