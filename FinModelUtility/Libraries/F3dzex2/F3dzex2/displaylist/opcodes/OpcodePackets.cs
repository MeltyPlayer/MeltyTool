using System;

using f3dzex2.displaylist.opcodes;
using f3dzex2.displaylist.opcodes.f3d;
using f3dzex2.displaylist.opcodes.f3dzex2;
using f3dzex2.image;
using f3dzex2.io;
using f3dzex2.model;

using fin.util.asserts;

using schema.binary;
using schema.binary.attributes;

namespace f3dzex2.displaylist;

[BinarySchema]
internal sealed partial class F3dCommandPacket : IBinaryDeserializable {
  [Ignore]
  [ProvideToContext]
  public required IReadOnlyN64Memory Memory { get; init; }

  public F3dOpcode Opcode { get; private set; }

  [SwitchOn(nameof(Opcode))]
  [SwitchCase(F3dOpcode.G_MTX, typeof(F3dMtxPayload))]
  [SwitchCase(F3dOpcode.G_POPMTX, typeof(Zero7Payload))]
  [SwitchCase(F3dOpcode.G_VTX, typeof(F3dVtxPayload))]
  [SwitchCase(F3dOpcode.G_DL, typeof(DlPayload))]
  [SwitchCase(F3dOpcode.G_ENDDL, typeof(EndDlZero7Payload))]
  [SwitchCase(F3dOpcode.G_TRI1, typeof(F3dTri1Payload))]
  [SwitchCase(F3dOpcode.G_SETENVCOLOR, typeof(Zero3RgbaPayload))]
  [SwitchCase(F3dOpcode.G_SETFOGCOLOR, typeof(Zero3FogRgbaPayload))]
  [SwitchCase(F3dOpcode.G_SETTIMG, typeof(F3dSetTimgPayload))]
  [SwitchCase(F3dOpcode.G_SETGEOMETRYMODE, typeof(SetGeomModePayload))]
  [SwitchCase(F3dOpcode.G_CLEARGEOMETRYMODE, typeof(ClearGeomModePayload))]
  [SwitchCase(F3dOpcode.G_TEXTURE, typeof(F3dTexturePayload))]
  [SwitchCase(F3dOpcode.G_SETTILE, typeof(SetTilePayload))]
  [SwitchCase(F3dOpcode.G_SETTILESIZE, typeof(SetTileSizePayload))]
  [SwitchCase(F3dOpcode.G_SETCOMBINE, typeof(SetCombinePayload))]
  [SwitchCase(F3dOpcode.G_LOADBLOCK, typeof(LoadBlockPayload))]
  [SwitchCase(F3dOpcode.G_MOVEMEM, typeof(F3dMoveMemPayload))]
  [SwitchCase(F3dOpcode.G_SETPRIMCOLOR, typeof(PrimColorPayload))]
  [SwitchCase(F3dOpcode.G_SETOTHERMODE_L, typeof(F3dSetOtherModeLPayload))]
  [SwitchCase(F3dOpcode.G_SETOTHERMODE_H, typeof(F3dSetOtherModeHPayload))]
  [SwitchCase(F3dOpcode.G_MOVEWORD, typeof(F3dNoop7Payload))]
  [SwitchCaseRange(F3dOpcode.G_RDPLOADSYNC, F3dOpcode.G_RDPFULLSYNC, typeof(F3dZeroNoop7Payload))]
  [SwitchCase(typeof(F3dZeroNoop7Payload), F3dOpcode.G_SPNOOP, F3dOpcode.G_NOOP)]
  [SwitchDefault(null)]
  public object? Payload { get; private set; }
}

[BinarySchema]
internal sealed partial class F3dzex2CommandPacket : IBinaryDeserializable {
  [Ignore]
  [ProvideToContext]
  public required IReadOnlyN64Memory Memory { get; init; }

  public F3dzex2Opcode Opcode { get; private set; }

  [SwitchOn(nameof(Opcode))]
  [SwitchCase(F3dzex2Opcode.G_NOOP, typeof(F3dzex2Noop7Payload))]
  [SwitchCase(F3dzex2Opcode.G_DL, typeof(DlPayload))]
  [SwitchCase(F3dzex2Opcode.G_ENDDL, typeof(EndDl7Payload))]
  [SwitchCase(F3dzex2Opcode.G_VTX, typeof(F3dzex2VtxPayload))]
  [SwitchCase(F3dzex2Opcode.G_TRI1, typeof(F3dzex2Tri1Payload))]
  [SwitchCase(F3dzex2Opcode.G_TRI2, typeof(F3dzex2Tri2Payload))]
  [SwitchCase(F3dzex2Opcode.G_TEXTURE, typeof(F3dzex2TexturePayload))]
  [SwitchCase(F3dzex2Opcode.G_POPMTX, typeof(F3dzex2PopMtxPayload))]
  [SwitchCase(F3dzex2Opcode.G_SETCOMBINE, typeof(SetCombinePayload))]
  [SwitchCase(F3dzex2Opcode.G_SETTIMG, typeof(F3dzex2SetTimgPayload))]
  [SwitchCase(F3dzex2Opcode.G_SETTILE, typeof(SetTilePayload))]
  [SwitchCase(F3dzex2Opcode.G_SETPRIMCOLOR, typeof(PrimColorPayload))]
  [SwitchCase(F3dzex2Opcode.G_SETENVCOLOR, typeof(EnvColorSkip3RgbaPayload))]
  [SwitchCase(F3dzex2Opcode.G_SETTILESIZE, typeof(SetTileSizePayload))]
  [SwitchCase(F3dzex2Opcode.G_LOADBLOCK, typeof(LoadBlockPayload))]
  [SwitchCase(F3dzex2Opcode.G_GEOMETRYMODE, typeof(F3dzex2GeomModePayload))]
  [SwitchCase(F3dzex2Opcode.G_MTX, typeof(F3dzex2MtxPayload))]
  [SwitchCase(F3dzex2Opcode.G_LOADTLUT, typeof(F3dzex2LoadTlutPayload))]
  [SwitchCase(F3dzex2Opcode.G_MODIFYVTX, typeof(ModifyVtxPayload))]
  [SwitchCase(F3dzex2Opcode.G_SETOTHERMODE_L, typeof(F3dzex2SetOtherModeLPayload))]
  [SwitchCase(F3dzex2Opcode.G_SETOTHERMODE_H, typeof(F3dzex2SetOtherModeHPayload))]
  [SwitchCase(typeof(F3dzex2Noop23Payload), F3dzex2Opcode.G_TEXRECT, F3dzex2Opcode.G_TEXRECTFLIP)]
  [SwitchCase(F3dzex2Opcode.G_LOADTILE, typeof(LoadTilePayload))]
  [SwitchCase(typeof(F3dzex2Noop7Payload),
              F3dzex2Opcode.G_SETCIMG,
              F3dzex2Opcode.G_SETZIMG,
              F3dzex2Opcode.G_SETBLENDCOLOR,
              F3dzex2Opcode.G_CULLDL)]
  [SwitchCase(F3dzex2Opcode.G_BRANCH_Z, typeof(F3dzex2Noop15Payload))]
  [SwitchCaseRange(F3dzex2Opcode.G_RDPLOADSYNC, F3dzex2Opcode.G_RDPFULLSYNC, typeof(F3dzex2Noop7Payload))]
  [SwitchDefault(null)]
  public object? Payload { get; private set; }
}

[BinarySchema]
internal sealed partial class DolphinF3dzex2CommandPacket : IBinaryDeserializable {
  [Ignore]
  [ProvideToContext]
  public required IReadOnlyN64Memory Memory { get; init; }

  public F3dzex2Opcode Opcode { get; private set; }

  [SwitchOn(nameof(Opcode))]
  [SwitchCase(F3dzex2Opcode.G_NOOP, typeof(F3dzex2Noop7Payload))]
  [SwitchCase(F3dzex2Opcode.G_DL, typeof(DlPayload))]
  [SwitchCase(F3dzex2Opcode.G_ENDDL, typeof(EndDl7Payload))]
  [SwitchCase(F3dzex2Opcode.G_VTX, typeof(F3dzex2VtxPayload))]
  [SwitchCase(F3dzex2Opcode.G_TRI1, typeof(F3dzex2Tri1Payload))]
  [SwitchCase(F3dzex2Opcode.G_TRI2, typeof(F3dzex2Tri2Payload))]
  [SwitchCase(F3dzex2Opcode.G_TEXTURE, typeof(F3dzex2TexturePayload))]
  [SwitchCase(F3dzex2Opcode.G_POPMTX, typeof(F3dzex2PopMtxPayload))]
  [SwitchCase(F3dzex2Opcode.G_SETCOMBINE, typeof(SetCombinePayload))]
  [SwitchCase(F3dzex2Opcode.G_SETTIMG, typeof(F3dzex2SetTimgPayload))]
  [SwitchCase(F3dzex2Opcode.G_SETTILE, typeof(SetTilePayload))]
  [SwitchCase(F3dzex2Opcode.G_SETPRIMCOLOR, typeof(PrimColorPayload))]
  [SwitchCase(F3dzex2Opcode.G_SETENVCOLOR, typeof(EnvColorSkip3RgbaPayload))]
  [SwitchCase(F3dzex2Opcode.G_SETTILESIZE, typeof(SetTileSizePayload))]
  [SwitchCase(F3dzex2Opcode.G_LOADBLOCK, typeof(LoadBlockPayload))]
  [SwitchCase(F3dzex2Opcode.G_GEOMETRYMODE, typeof(F3dzex2GeomModePayload))]
  [SwitchCase(F3dzex2Opcode.G_MTX, typeof(F3dzex2MtxPayload))]
  [SwitchCase(F3dzex2Opcode.G_LOADTLUT, typeof(DolphinLoadTlutPayload))]
  [SwitchCase(F3dzex2Opcode.G_MODIFYVTX, typeof(ModifyVtxPayload))]
  [SwitchCase(F3dzex2Opcode.G_SETOTHERMODE_L, typeof(F3dzex2SetOtherModeLPayload))]
  [SwitchCase(F3dzex2Opcode.G_SETOTHERMODE_H, typeof(F3dzex2SetOtherModeHPayload))]
  [SwitchCase(typeof(F3dzex2Noop23Payload), F3dzex2Opcode.G_TEXRECT, F3dzex2Opcode.G_TEXRECTFLIP)]
  [SwitchCase(F3dzex2Opcode.G_LOADTILE, typeof(LoadTilePayload))]
  [SwitchCase(typeof(F3dzex2Noop7Payload),
              F3dzex2Opcode.G_SETCIMG,
              F3dzex2Opcode.G_SETZIMG,
              F3dzex2Opcode.G_CULLDL)]
  [SwitchCase(F3dzex2Opcode.G_BRANCH_Z, typeof(F3dzex2Noop15Payload))]
  [SwitchCaseRange(F3dzex2Opcode.G_RDPLOADSYNC, F3dzex2Opcode.G_RDPFULLSYNC, typeof(F3dzex2Noop7Payload))]
  [SwitchDefault(null)]
  public object? Payload { get; private set; }
}

[BinarySchema]
[FixedSize(7)]
internal sealed partial class F3dMtxPayload : IBinaryDeserializable {
  public byte Params { get; private set; }

  [AssertBytes(0, 0)]
  public uint RamAddress { get; private set; }
}

[BinarySchema]
[FixedSize(7)]
[AssertBytes(0, 0, 0, 0, 0, 0, 0)]
internal sealed partial class Zero7Payload : IBinaryDeserializable;

[BinarySchema]
[FixedSize(7)]
[AssertBytes(0, 0, 0, 0, 0, 0, 0)]
internal sealed partial class EndDlZero7Payload : IBinaryDeserializable;

[BinarySchema]
[FixedSize(7)]
internal sealed partial class EndDl7Payload : IBinaryDeserializable;

[BinarySchema]
[FixedSize(7)]
internal sealed partial class ModifyVtxPayload : IBinaryDeserializable;

[BinarySchema]
[FixedSize(7)]
internal sealed partial class F3dVtxPayload : IBinaryDeserializable {
  [InjectFromContext]
  public IReadOnlyN64Memory Memory { get; private set; } = null!;

  private byte numVerticesMinusOneAndWriteOffset_;
  public ushort ByteLength { get; private set; }
  public uint SegmentedAddress { get; private set; }

  [Ignore]
  public byte NumVertices
    => (byte) ((this.numVerticesMinusOneAndWriteOffset_ >> 4) + 1);

  [Ignore]
  public byte WriteOffset
    => (byte) (this.numVerticesMinusOneAndWriteOffset_ & 0xF);

  [RLogic]
  private void ValidateByteLength_(IBinaryReader _)
    => Asserts.Equal((ushort) (this.NumVertices * 0x10), this.ByteLength);

  [RAtPointer(nameof(SegmentedAddress), Resolver = nameof(Memory))]
  [RElementCount(nameof(NumVertices))]
  public F3dVertex[] Vertices { get; private set; } = [];
}

[BinarySchema]
[FixedSize(7)]
internal sealed partial class F3dzex2VtxPayload : IBinaryDeserializable {
  [InjectFromContext]
  public IReadOnlyN64Memory Memory { get; private set; } = null!;

  private ushort rawNumVertices_;
  private byte rawWriteOffset_;
  public uint SegmentedAddress { get; private set; }

  [Ignore]
  public byte NumVerticesToLoad => (byte) (this.rawNumVertices_ >> 4);

  [Ignore]
  public byte IndexToBeginStoringVertices
    => (byte) ((this.rawWriteOffset_ >> 1) - this.NumVerticesToLoad);

  [RAtPointer(nameof(SegmentedAddress), Resolver = nameof(Memory))]
  [RElementCount(nameof(NumVerticesToLoad))]
  public F3dVertex[] Vertices { get; private set; } = [];
}

[BinarySchema]
[FixedSize(7)]
internal sealed partial class DlPayload : IBinaryDeserializable {
  public byte PushFlag { get; private set; }

  [AssertBytes(0, 0)]
  public uint Address { get; private set; }
}

[BinarySchema]
[FixedSize(7)]
internal sealed partial class F3dTri1Payload : IBinaryDeserializable {
  [AssertBytes(0, 0, 0, 0)]
  public byte VertexIndexA { get; private set; }

  public byte VertexIndexB { get; private set; }
  public byte VertexIndexC { get; private set; }
}

[BinarySchema]
[FixedSize(7)]
internal sealed partial class F3dzex2Tri1Payload : IBinaryDeserializable {
  [Ignore]
  public Tri1OpcodeCommand Command { get; private set; } = null!;

  [RLogic]
  private void Read_(IBinaryReader br)
    => this.Command = F3dzex2Util.ParseTri1OpcodeCommand(br);
}

[BinarySchema]
[FixedSize(7)]
internal sealed partial class F3dzex2Tri2Payload : IBinaryDeserializable {
  [Ignore]
  public Tri2OpcodeCommand Command { get; private set; } = null!;

  [RLogic]
  private void Read_(IBinaryReader br)
    => this.Command = F3dzex2Util.ParseTri2OpcodeCommand(br);
}

[BinarySchema]
[FixedSize(7)]
internal sealed partial class Zero3RgbaPayload : IBinaryDeserializable {
  [AssertBytes(0, 0, 0)]
  public byte R { get; private set; }

  public byte G { get; private set; }
  public byte B { get; private set; }
  public byte A { get; private set; }
}

[BinarySchema]
[FixedSize(7)]
internal sealed partial class Zero3FogRgbaPayload : IBinaryDeserializable {
  [AssertBytes(0, 0, 0)]
  public byte R { get; private set; }

  public byte G { get; private set; }
  public byte B { get; private set; }
  public byte A { get; private set; }
}

[BinarySchema]
[FixedSize(7)]
internal sealed partial class PrimColorPayload : IBinaryDeserializable {
  [SkipToPosition(3)]
  public byte R { get; private set; }

  public byte G { get; private set; }
  public byte B { get; private set; }
  public byte A { get; private set; }
}

[BinarySchema]
[FixedSize(7)]
internal sealed partial class EnvColorSkip3RgbaPayload : IBinaryDeserializable {
  [SkipToPosition(3)]
  public byte R { get; private set; }

  public byte G { get; private set; }
  public byte B { get; private set; }
  public byte A { get; private set; }
}

[BinarySchema]
[FixedSize(7)]
internal sealed partial class F3dSetTimgPayload : IBinaryDeserializable {
  public byte ImageFormatByte { get; private set; }

  [AssertBytes(0, 0)]
  public uint TextureSegmentedAddress { get; private set; }
}

[BinarySchema]
[FixedSize(7)]
internal sealed partial class F3dzex2SetTimgPayload : IBinaryDeserializable {
  public byte ImageFormatByte { get; private set; }
  public ushort Args { get; private set; }
  public uint TextureSegmentedAddress { get; private set; }
}

[BinarySchema]
[FixedSize(7)]
internal sealed partial class SetGeomModePayload : IBinaryDeserializable {
  [AssertBytes(0, 0, 0)]
  public GeometryMode FlagsToEnable { get; private set; }
}

[BinarySchema]
[FixedSize(7)]
internal sealed partial class ClearGeomModePayload : IBinaryDeserializable {
  [AssertBytes(0, 0, 0)]
  public GeometryMode FlagsToDisable { get; private set; }
}

[BinarySchema]
[FixedSize(7)]
internal sealed partial class F3dzex2GeomModePayload : IBinaryDeserializable {
  [IntegerFormat(IntegerType.UInt24)]
  public uint RawClearMask { get; private set; }

  public uint SetMask { get; private set; }
}

[BinarySchema]
[FixedSize(7)]
internal sealed partial class F3dzex2MtxPayload : IBinaryDeserializable {
  [AssertBytes(0x38, 0x00)]
  public byte RawParams { get; private set; }

  public uint RamAddress { get; private set; }
}

[BinarySchema]
[FixedSize(7)]
internal sealed partial class F3dzex2PopMtxPayload : IBinaryDeserializable {
  [AssertBytes(0x38, 0x00, 0x02)]
  public uint RawByteCount { get; private set; }
}

[BinarySchema]
[FixedSize(7)]
internal sealed partial class F3dTexturePayload : IBinaryDeserializable {
  [Ignore]
  public TextureOpcodeCommand Command { get; private set; } = null!;

  [RLogic]
  private void Read_(IBinaryReader br)
    => this.Command = F3dUtil.ParseTextureOpcodeCommand(br, false);
}

[BinarySchema]
[FixedSize(7)]
internal sealed partial class F3dzex2TexturePayload : IBinaryDeserializable {
  [Ignore]
  public TextureOpcodeCommand Command { get; private set; } = null!;

  [RLogic]
  private void Read_(IBinaryReader br)
    => this.Command = F3dUtil.ParseTextureOpcodeCommand(br, true);
}

[BinarySchema]
[FixedSize(7)]
internal sealed partial class SetTilePayload : IBinaryDeserializable {
  [Ignore]
  public SetTileOpcodeCommand Command { get; private set; } = null!;

  [RLogic]
  private void Read_(IBinaryReader br)
    => this.Command = F3dUtil.ParseSetTileOpcodeCommand(br);
}

[BinarySchema]
[FixedSize(7)]
internal sealed partial class SetTileSizePayload : IBinaryDeserializable {
  [Ignore]
  public SetTileSizeOpcodeCommand Command { get; private set; } = null!;

  [RLogic]
  private void Read_(IBinaryReader br)
    => this.Command = F3dUtil.ParseSetTileSizeOpcodeCommand(br);
}

[BinarySchema]
[FixedSize(7)]
internal sealed partial class LoadTilePayload : IBinaryDeserializable {
  [Ignore]
  public LoadTileOpcodeCommand Command { get; private set; } = null!;

  [RLogic]
  private void Read_(IBinaryReader br)
    => this.Command = F3dUtil.ParseLoadTileOpcodeCommand(br);
}

[BinarySchema]
[FixedSize(7)]
internal sealed partial class SetCombinePayload : IBinaryDeserializable {
  [Ignore]
  public SetCombineOpcodeCommand Command { get; private set; } = null!;

  [RLogic]
  private void Read_(IBinaryReader br)
    => this.Command = F3dUtil.ParseSetCombineOpcodeCommand(br);
}

[BinarySchema]
[FixedSize(7)]
internal sealed partial class LoadBlockPayload : IBinaryDeserializable {
  [Ignore]
  public LoadBlockOpcodeCommand Command { get; private set; } = null!;

  [RLogic]
  private void Read_(IBinaryReader br)
    => this.Command = F3dUtil.ParseLoadBlockOpcodeCommand(br);
}

[BinarySchema]
[FixedSize(7)]
internal sealed partial class F3dzex2LoadTlutPayload : IBinaryDeserializable {
  [Ignore]
  public LoadTlutOpcodeCommand Command { get; private set; } = null!;

  [RLogic]
  private void Read_(IBinaryReader br)
    => this.Command = F3dzex2Util.ParseLoadTlutOpcodeCommand(br);
}

[BinarySchema]
[FixedSize(7)]
internal sealed partial class DolphinLoadTlutPayload : IBinaryDeserializable {
  [Ignore]
  public LoadTlutOpcodeCommand Command { get; private set; } = null!;

  [RLogic]
  private void Read_(IBinaryReader br) {
    var pos = br.Position;
    var prms = br.ReadUInt24();
    br.Position = pos;
    this.Command = prms == 0
        ? F3dzex2Util.ParseLoadTlutOpcodeCommand(br)
        : F3dzex2Util.ParseDolphinLoadTlutOpcodeCommand(br);
  }
}

[BinarySchema]
[FixedSize(7)]
internal sealed partial class F3dMoveMemPayload : IBinaryDeserializable {
  public byte CommandType { get; private set; }
  public ushort SizeInBytes { get; private set; }
  public uint SegmentedAddress { get; private set; }
}

[BinarySchema]
[FixedSize(7)]
internal sealed partial class F3dSetOtherModeLPayload : IBinaryDeserializable {
  [AssertBytes(0)]
  public byte Shift { get; private set; }

  public byte Length { get; private set; }
  public uint Data { get; private set; }
}

[BinarySchema]
[FixedSize(7)]
internal sealed partial class F3dSetOtherModeHPayload : IBinaryDeserializable {
  [AssertBytes(0)]
  public byte Shift { get; private set; }

  public byte Length { get; private set; }
  public uint Data { get; private set; }
}

[BinarySchema]
[FixedSize(7)]
internal sealed partial class F3dzex2SetOtherModeLPayload : IBinaryDeserializable {
  [Ignore]
  public SetOtherModeLOpcodeCommand Command { get; private set; } = null!;

  [RLogic]
  private void Read_(IBinaryReader br)
    => this.Command = F3dzex2Util.ParseSetOtherModeLOpcodeCommand(br);
}

[BinarySchema]
[FixedSize(7)]
internal sealed partial class F3dzex2SetOtherModeHPayload : IBinaryDeserializable {
  [Ignore]
  public SetOtherModeHOpcodeCommand Command { get; private set; } = null!;

  [RLogic]
  private void Read_(IBinaryReader br)
    => this.Command = F3dzex2Util.ParseSetOtherModeHOpcodeCommand(br);
}

[BinarySchema]
[FixedSize(7)]
internal sealed partial class F3dNoop7Payload : IBinaryDeserializable {
  [SwitchTag]
  public F3dOpcode Opcode { get; set; }
}

[BinarySchema]
[FixedSize(7)]
[AssertBytes(0, 0, 0, 0, 0, 0, 0)]
internal sealed partial class F3dZeroNoop7Payload : IBinaryDeserializable {
  [SwitchTag]
  public F3dOpcode Opcode { get; set; }
}

[BinarySchema]
[FixedSize(7)]
internal sealed partial class F3dzex2Noop7Payload : IBinaryDeserializable {
  [SwitchTag]
  public F3dzex2Opcode Opcode { get; set; }
}

[BinarySchema]
[FixedSize(15)]
internal sealed partial class F3dzex2Noop15Payload : IBinaryDeserializable {
  [SwitchTag]
  public F3dzex2Opcode Opcode { get; set; }
}

[BinarySchema]
[FixedSize(23)]
internal sealed partial class F3dzex2Noop23Payload : IBinaryDeserializable {
  [SwitchTag]
  public F3dzex2Opcode Opcode { get; set; }
}
