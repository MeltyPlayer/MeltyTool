using System;

using fin.util.asserts;

using schema.binary;
using schema.binary.attributes;


namespace f3dzex2.displaylist.opcodes.f3dzex2;

public static partial class F3dzex2Util {
  public static LoadTlutOpcodeCommand ParseLoadTlutOpcodeCommand(
      IBinaryReader br) {
    br.Position -= 1;
    var p = br.ReadNew<LoadTlutRawPacket_>();
    Asserts.Equal(0u, p.AssertZero);

    return new LoadTlutOpcodeCommand {
        TileDescriptorIndex = p.TileDescriptorIndex,
        NumColorsToLoad = (ushort) (p.NumColorsToLoadMinusOne + 1),
    };
  }

  public static LoadTlutOpcodeCommand ParseDolphinLoadTlutOpcodeCommand(
      IBinaryReader br) {
    br.Position -= 1;
    var p = br.ReadNew<DolphinLoadTlutRawPacket_>();
    Asserts.Equal((byte) 2, p.Type);

    return new LoadTlutOpcodeCommand {
        TileDescriptorIndex = p.TileDescriptorIndex,
        NumColorsToLoad = p.NumColorsToLoad,
    };
  }

  public static Tri1OpcodeCommand ParseTri1OpcodeCommand(IBinaryReader br)
    => new() {
        VertexIndexA = (byte) (br.ReadByte() >> 1),
        VertexIndexB = (byte) (br.ReadByte() >> 1),
        VertexIndexC = (byte) (br.ReadByte() >> 1),
    };

  public static Tri2OpcodeCommand ParseTri2OpcodeCommand(IBinaryReader br) {
    var p = br.ReadNew<Tri2RawPacket_>();
    return new Tri2OpcodeCommand {
        VertexIndexA0 = (byte) (p.A0 >> 1),
        VertexIndexB0 = (byte) (p.B0 >> 1),
        VertexIndexC0 = (byte) (p.C0 >> 1),
        VertexIndexA1 = (byte) (p.A1 >> 1),
        VertexIndexB1 = (byte) (p.B1 >> 1),
        VertexIndexC1 = (byte) (p.C1 >> 1),
    };
  }

  public static SetOtherModeHOpcodeCommand ParseSetOtherModeHOpcodeCommand(
      IBinaryReader br) {
    var p = br.ReadNew<SetOtherModeRawPacket_>();
    var len = (ushort) (p.RawLen + 1);
    var sft = (ushort) Math.Max(0, 32 - len - p.RawShift);

    return new SetOtherModeHOpcodeCommand {
        Length = len,
        Shift = sft,
        Data = p.Data,
    };
  }

  public static SetOtherModeLOpcodeCommand ParseSetOtherModeLOpcodeCommand(
      IBinaryReader br) {
    var p = br.ReadNew<SetOtherModeRawPacket_>();
    var len = (ushort) (p.RawLen + 1);
    var sft = (ushort) Math.Max(0, 32 - len - p.RawShift);

    return new SetOtherModeLOpcodeCommand {
        Length = len,
        Shift = sft,
        Data = p.Data,
    };
  }

  [BitFieldSchema<ulong>(BitOrder.MsbFirst, AllowUnusedBits = true)]
  private partial struct LoadTlutRawPacket_ : IBinaryConvertible {
    [Bits(8)]
    public partial byte Opcode { get; set; }

    [Bits(24)]
    public partial uint AssertZero { get; set; }

    [PadBits(4)]
    [Bits(4)]
    public partial TileDescriptorIndex TileDescriptorIndex { get; set; }

    [Bits(10)]
    public partial ushort NumColorsToLoadMinusOne { get; set; }
  }

  [BitFieldSchema<ulong>(BitOrder.MsbFirst, AllowUnusedBits = true)]
  private partial struct DolphinLoadTlutRawPacket_ : IBinaryConvertible {
    [Bits(8)]
    public partial byte Opcode { get; set; }

    [Bits(2)]
    public partial byte Type { get; set; }

    [PadBits(2)]
    [Bits(4)]
    public partial TileDescriptorIndex TileDescriptorIndex { get; set; }

    [PadBits(2)]
    [Bits(14)]
    public partial ushort NumColorsToLoad { get; set; }
  }

  [BinarySchema]
  private partial struct Tri2RawPacket_ : IBinaryConvertible {
    public byte A0 { get; private set; }
    public byte B0 { get; private set; }
    public byte C0 { get; private set; }
    private byte unk0_;
    public byte A1 { get; private set; }
    public byte B1 { get; private set; }
    public byte C1 { get; private set; }
  }

  [BinarySchema]
  private partial struct SetOtherModeRawPacket_ : IBinaryConvertible {
    private byte pad_;
    public byte RawShift { get; private set; }
    public byte RawLen { get; private set; }
    public uint Data { get; private set; }
  }
}