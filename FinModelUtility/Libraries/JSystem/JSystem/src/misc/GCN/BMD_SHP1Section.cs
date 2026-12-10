using System.Collections.Generic;
using System.Linq;

using fin.schema;

using gx;
using gx.displayList;

using jsystem.G3D_Binary_File_Format;
using jsystem.schema.j3dgraph.bmd.shp1;

using schema.binary;
using schema.binary.attributes;

#pragma warning disable CS8604


namespace jsystem.GCN;

public partial class BMD {
  [BinarySchema]
  [PositionScope]
  public partial class SHP1Section : IBinaryDeserializable {
    public const string Signature = "SHP1";
    private readonly string magic_ = Signature;
    private uint size_;

    public ushort NrBatch { get; private set; }
    public ushort Padding;
    public uint BatchesOffset;
    public uint ShapeRemapTableOffset;
    public uint Zero;
    public uint BatchAttribsOffset;
    public uint MatrixTableOffset;
    public uint DataOffset;
    public uint MatrixDataOffset;
    public uint PacketLocationsOffset;

    [RAtPosition(nameof(BatchesOffset))]
    [RSequenceLength(nameof(NrBatch))]
    public Batch[] Batches;

    [RAtPosition(nameof(ShapeRemapTableOffset))]
    [RSequenceLength(nameof(NrBatch))]
    public short[] ShapeRemapTable;

    [ReadLogic]
    private void SeekToEnd_(IBinaryReader br) {
      br.Position = (long) this.size_;
    }

    public enum MatrixType : byte {
      Mtx = 0,
      BBoard = 1,
      YBBoard = 2,
      Multi = 3,
    }

    [BinarySchema]
    public partial class Batch : IBinaryDeserializable, IChildOf<SHP1Section> {
      public SHP1Section Parent { get; set; }

      public MatrixType MatrixType;

      [Unknown]
      public byte Unknown1;

      public ushort NrPacket;
      public ushort AttribsOffset;
      public ushort FirstMatrixData;
      public ushort FirstPacketLocation;

      [Unknown]
      public ushort Unknown2;

      public float BoundingSphereReadius;
      public readonly float[] BoundingBoxMin = new float[3];
      public readonly float[] BoundingBoxMax = new float[3];

      [Ignore]
      private uint FullAttribsOffset_
        => this.Parent.BatchAttribsOffset + this.AttribsOffset;

      [RAtPosition(nameof(FullAttribsOffset_))]
      private readonly BatchAttributes batchAttributes_ = new();

      [Ignore]
      public PacketLocation[] PacketLocations;

      [Ignore]
      public Packet[] Packets;

      [ReadLogic]
      private void ReadPackets_(IBinaryReader br) {
        var tmpPos = br.Position;
        this.Packets = new Packet[(int) this.NrPacket];
        this.PacketLocations = new PacketLocation[(int) this.NrPacket];
        for (int index = 0; index < (int) this.NrPacket; ++index) {
          br.Position =
              (long) this.Parent.PacketLocationsOffset +
              (long) (((int) this.FirstPacketLocation + index) * 8);
          this.PacketLocations[index] = br.ReadNew<PacketLocation>();

          br.Position =
              (long) this.Parent.DataOffset +
              (long) this.PacketLocations[index].Offset;
          this.Packets[index] = new Packet(br,
                                           (int) this.PacketLocations[index]
                                               .Size,
                                           this.batchAttributes_);
          br.Position =
              (long) this.Parent.MatrixDataOffset +
              (long) (((int) this.FirstMatrixData + index) * 8);
          this.Packets[index].MatrixData = br.ReadNew<MatrixData>();
          br.Position =
              (long) this.Parent.MatrixTableOffset +
              (long) (2U *
                      this.Packets[index].MatrixData
                          .FirstIndex);
          this.Packets[index].MatrixTable =
              br.ReadUInt16s((int) this.Packets[index].MatrixData.Count);
        }
        br.Position = tmpPos;
      }

      public sealed class Packet {
        public Primitive[] Primitives;
        public ushort[] MatrixTable;
        public MatrixData MatrixData;

        public Packet(
            IBinaryReader br,
            int Length,
            IVertexDescriptor vertexDescriptor) {
          List<Primitive> primitiveList = [];
          var gxDisplayListReader = new GxDisplayListReader();
          br.ScopedRead(
              Length,
              () => {
                while (!br.Eof) {
                  var gxPrimitive
                      = gxDisplayListReader.Read(br, vertexDescriptor);
                  if (gxPrimitive == null) {
                    continue;
                  }

                  var primitive = new Primitive();
                  primitive.Type = gxPrimitive.PrimitiveType;
                  primitive.Points
                      = gxPrimitive
                        .Vertices
                        .Select(v => {
                          var index = new Primitive.Index();

                          index.PosIndex = v.PositionIndex;
                          index.MatrixIndex = v.JointIndex ?? 0;
                          index.NormalIndex = v.NormalIndex;
                          index.ColorIndices = v.ColorIndices;
                          index.TexCoordIndices = v.TexCoordIndices;

                          return index;
                        })
                        .ToArray();

                  primitiveList.Add(primitive);
                }
              });

          this.Primitives = primitiveList.ToArray();
        }

        public sealed class Primitive {
          public GxPrimitiveType Type;
          public Index[] Points;

          public sealed class Index {
            public ushort?[] ColorIndices;
            public ushort?[] TexCoordIndices;
            public ushort MatrixIndex;
            public ushort PosIndex;
            public ushort? NormalIndex;
          }
        }
      }
    }
  }
}