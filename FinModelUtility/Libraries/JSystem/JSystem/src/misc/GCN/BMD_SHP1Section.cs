using System.Collections.Generic;
using System.Linq;

using fin.schema;

using gx;
using gx.displayList;

using jsystem.schema.j3dgraph.bmd.shp1;

using schema.binary;
using schema.binary.attributes;

#pragma warning disable CS8604


namespace jsystem.GCN;

public partial class BMD {
  [BinarySchema]
  [BasePositionScope]
  [Endianness(Endianness.BigEndian)]
  public partial class SHP1Section : IBinaryConvertible {
    public const string Signature = "SHP1";

    [CharCount(4)]
    private string magic_ = Signature;

    [WSizeOfMember(nameof(Data), IncludedHeaderBytes = 8)]
    private uint size_;

    [RScopedSize(nameof(size_), IncludedHeaderBytes = 8)]
    private Shp1Data Data { get; } = new();

    [Ignore]
    public ushort NrBatch => this.Data.NrBatch;

    [Ignore]
    public ushort Padding => this.Data.Padding;

    [Ignore]
    public uint BatchesOffset => this.Data.BatchesOffset;

    [Ignore]
    public uint ShapeRemapTableOffset => this.Data.ShapeRemapTableOffset;

    [Ignore]
    public uint Zero => this.Data.Zero;

    [Ignore]
    public uint BatchAttribsOffset => this.Data.BatchAttribsOffset;

    [Ignore]
    public uint MatrixTableOffset => this.Data.MatrixTableOffset;

    [Ignore]
    public uint DataOffset => this.Data.DataOffset;

    [Ignore]
    public uint MatrixDataOffset => this.Data.MatrixDataOffset;

    [Ignore]
    public uint PacketLocationsOffset => this.Data.PacketLocationsOffset;

    [Ignore]
    public Batch[] Batches => this.Data.Batches;

    [Ignore]
    public short[] ShapeRemapTable => this.Data.ShapeRemapTable;

    public enum MatrixType : byte {
      Mtx = 0,
      BBoard = 1,
      YBBoard = 2,
      Multi = 3,
    }

    [BinarySchema]
    private sealed partial class Shp1Data : IBinaryConvertible {
      [Ignore]
      public ushort NrBatch;

      [Ignore]
      public ushort Padding;

      [Ignore]
      public uint BatchesOffset;

      [Ignore]
      public uint ShapeRemapTableOffset;

      [Ignore]
      public uint Zero;

      [Ignore]
      public uint BatchAttribsOffset;

      [Ignore]
      public uint MatrixTableOffset;

      [Ignore]
      public uint DataOffset;

      [Ignore]
      public uint MatrixDataOffset;

      [Ignore]
      public uint PacketLocationsOffset;

      [Ignore]
      public Batch[] Batches = [];

      [Ignore]
      public short[] ShapeRemapTable = [];

      [RLogic]
      private void ReadBody_(IBinaryReader br) {
        this.NrBatch = br.ReadUInt16();
        this.Padding = br.ReadUInt16();
        this.BatchesOffset = br.ReadUInt32();
        this.ShapeRemapTableOffset = br.ReadUInt32();
        this.Zero = br.ReadUInt32();
        this.BatchAttribsOffset = br.ReadUInt32();
        this.MatrixTableOffset = br.ReadUInt32();
        this.DataOffset = br.ReadUInt32();
        this.MatrixDataOffset = br.ReadUInt32();
        this.PacketLocationsOffset = br.ReadUInt32();

        br.Position = (long) this.BatchesOffset;
        this.Batches = br.ReadNews<Batch>(this.NrBatch);

        br.Position = (long) this.ShapeRemapTableOffset;
        this.ShapeRemapTable = br.ReadInt16s(this.NrBatch);

        foreach (var batch in this.Batches) {
          br.Position = (long) this.BatchAttribsOffset + batch.AttribsOffset;
          batch.BatchAttributes = br.ReadNew<BatchAttributes>();

          var nrPacket = (int) batch.NrPacket;
          batch.PacketLocations = new PacketLocation[nrPacket];
          batch.Packets = new Batch.Packet[nrPacket];

          for (var index = 0; index < nrPacket; ++index) {
            br.Position = (long) this.PacketLocationsOffset +
                          (long) (((int) batch.FirstPacketLocation + index) * 8);
            var pktLoc = batch.PacketLocations[index] =
                br.ReadNew<PacketLocation>();

            br.Position = (long) this.DataOffset + (long) pktLoc.Offset;
            var pkt = batch.Packets[index] = new Batch.Packet(
                br,
                (int) pktLoc.Size,
                batch.BatchAttributes);

            br.Position = (long) this.MatrixDataOffset +
                          (long) (((int) batch.FirstMatrixData + index) * 8);
            pkt.MatrixData = br.ReadNew<MatrixData>();

            br.Position = (long) this.MatrixTableOffset +
                          (long) (2U * pkt.MatrixData.FirstIndex);
            pkt.MatrixTable = br.ReadUInt16s((int) pkt.MatrixData.Count);
          }
        }
      }

      [WLogic]
      private void WriteBody_(IBinaryWriter bw) {
        var batchesLabel = bw.CreateLabel();
        var remapLabel = bw.CreateLabel();
        var batchAttribsLabel = bw.CreateLabel();
        var matrixTableLabel = bw.CreateLabel();
        var dataLabel = bw.CreateLabel();
        var matrixDataLabel = bw.CreateLabel();
        var packetLocsLabel = bw.CreateLabel();

        bw.WriteUInt16((ushort) this.Batches.Length);
        bw.WriteUInt16(this.Padding);
        bw.WritePointerToLabel(IntegerType.UInt32, batchesLabel);
        bw.WritePointerToLabel(IntegerType.UInt32, remapLabel);
        bw.WriteUInt32(this.Zero);
        bw.WritePointerToLabel(IntegerType.UInt32, batchAttribsLabel);
        bw.WritePointerToLabel(IntegerType.UInt32, matrixTableLabel);
        bw.WritePointerToLabel(IntegerType.UInt32, dataLabel);
        bw.WritePointerToLabel(IntegerType.UInt32, matrixDataLabel);
        bw.WritePointerToLabel(IntegerType.UInt32, packetLocsLabel);

        var distinctAttribs = new List<BatchAttributes>();
        var seenAttribOffsets = new Dictionary<ushort, ushort>();
        var nextAttribOffset = 0;

        var matrixTable = new List<ushort>();
        var packetDataChunks = new List<byte[]>();
        var dataOffset = 0u;
        var matrixDatas = new List<MatrixData>();
        var packetLocs = new List<PacketLocation>();

        foreach (var batch in this.Batches) {
          if (!seenAttribOffsets.TryGetValue(
                  batch.AttribsOffset,
                  out var mappedAttribOffset)) {
            mappedAttribOffset = checked((ushort) nextAttribOffset);
            seenAttribOffsets[batch.AttribsOffset] = mappedAttribOffset;
            distinctAttribs.Add(batch.BatchAttributes);
            nextAttribOffset += batch.BatchAttributes.ByteLength;
          }

          batch.AttribsOffset = mappedAttribOffset;
          batch.FirstMatrixData = checked((ushort) matrixDatas.Count);
          batch.FirstPacketLocation = checked((ushort) packetLocs.Count);
          batch.NrPacket = checked((ushort) batch.Packets.Length);

          for (var i = 0; i < batch.Packets.Length; ++i) {
            var pkt = batch.Packets[i];
            pkt.MatrixData.FirstIndex = checked((uint) matrixTable.Count);
            pkt.MatrixData.Count = checked((ushort) pkt.MatrixTable.Length);
            matrixDatas.Add(pkt.MatrixData);
            matrixTable.AddRange(pkt.MatrixTable);

            var pktLoc = batch.PacketLocations[i];
            pktLoc.Size = checked((uint) pkt.RawBytes.Length);
            pktLoc.Offset = dataOffset;
            packetLocs.Add(pktLoc);
            packetDataChunks.Add(pkt.RawBytes);
            dataOffset += pktLoc.Size;
          }
        }

        bw.Align(4);
        bw.MarkLabel(batchesLabel);
        foreach (var batch in this.Batches) {
          batch.Write(bw);
        }

        bw.Align(4);
        bw.MarkLabel(remapLabel);
        bw.WriteInt16s(this.ShapeRemapTable);

        bw.Align(4);
        bw.MarkLabel(batchAttribsLabel);
        foreach (var attribs in distinctAttribs) {
          attribs.Write(bw);
        }

        bw.Align(4);
        bw.MarkLabel(matrixTableLabel);
        bw.WriteUInt16s(matrixTable.ToArray());

        bw.Align(32);
        bw.MarkLabel(dataLabel);
        foreach (var chunk in packetDataChunks) {
          bw.WriteBytes(chunk);
        }

        bw.Align(4);
        bw.MarkLabel(matrixDataLabel);
        foreach (var md in matrixDatas) {
          md.Write(bw);
        }

        bw.Align(4);
        bw.MarkLabel(packetLocsLabel);
        foreach (var pktLoc in packetLocs) {
          pktLoc.Write(bw);
        }
      }
    }

    [BinarySchema]
    public partial class Batch : IBinaryConvertible {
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
      public BatchAttributes BatchAttributes { get; set; } = new();

      [Ignore]
      public PacketLocation[] PacketLocations { get; set; } = [];

      [Ignore]
      public Packet[] Packets { get; set; } = [];

      public sealed class Packet {
        public Primitive[] Primitives;
        public ushort[] MatrixTable;
        public MatrixData MatrixData;
        public byte[] RawBytes { get; }

        public Packet(
            IBinaryReader br,
            int Length,
            IVertexDescriptor vertexDescriptor) {
          var startPos = br.Position;
          this.RawBytes = br.ReadBytes(Length);
          br.Position = startPos;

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