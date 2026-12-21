using System;

using f3dzex2.image;
using f3dzex2.io;

using schema.binary;


namespace f3dzex2.displaylist.opcodes.f3d;

public sealed class F3dOpcodeParser : IOpcodeParser {
  public IOpcodeCommand Parse(IReadOnlyN64Memory n64Memory,
                              IDisplayListReader dlr,
                              SchemaBinaryReader br) {
    var packet = new F3dCommandPacket { Memory = n64Memory };
    packet.Read(br);

    return packet.Payload switch {
        F3dMtxPayload p => new MtxOpcodeCommand {
            Params = p.Params,
            RamAddress = p.RamAddress,
        },
        Zero7Payload => new PopMtxOpcodeCommand { NumberOfMatrices = 1 },
        F3dVtxPayload p => new VtxOpcodeCommand {
            Vertices = p.Vertices,
            IndexToBeginStoringVertices = p.WriteOffset,
        },
        DlPayload p => new DlOpcodeCommand {
            SegmentedAddress = p.Address,
            PossibleBranches =
                dlr.ReadPossibleDisplayLists(n64Memory, this, p.Address),
            PushCurrentDlToStack = p.PushFlag == 0,
        },
        EndDlZero7Payload => new EndDlOpcodeCommand(),
        F3dTri1Payload p => new Tri1OpcodeCommand {
            VertexOrder = TriVertexOrder.ABC,
            VertexIndexA = (byte) (p.VertexIndexA / 0xA),
            VertexIndexB = (byte) (p.VertexIndexB / 0xA),
            VertexIndexC = (byte) (p.VertexIndexC / 0xA),
        },
        Zero3RgbaPayload p => new SetEnvColorOpcodeCommand {
            R = p.R, G = p.G, B = p.B, A = p.A,
        },
        Zero3FogRgbaPayload p => new SetFogColorOpcodeCommand {
            R = p.R, G = p.G, B = p.B, A = p.A,
        },
        F3dSetTimgPayload p => CreateSetTimg_(p),
        SetGeomModePayload p => new SetGeometryModeOpcodeCommand {
            FlagsToEnable = p.FlagsToEnable,
        },
        ClearGeomModePayload p => new ClearGeometryModeOpcodeCommand {
            FlagsToDisable = p.FlagsToDisable,
        },
        F3dTexturePayload p => p.Command,
        SetTilePayload p => p.Command,
        SetTileSizePayload p => p.Command,
        SetCombinePayload p => p.Command,
        LoadBlockPayload p => p.Command,
        F3dMoveMemPayload p => new MoveMemOpcodeCommand {
            DmemAddress = (DmemAddress) p.CommandType,
            SegmentedAddress = p.SegmentedAddress,
        },
        PrimColorPayload p => new SetPrimColorOpcodeCommand {
            R = p.R, G = p.G, B = p.B, A = p.A,
        },
        F3dSetOtherModeLPayload p => new SetOtherModeLOpcodeCommand {
            Shift = p.Shift, Length = p.Length, Data = p.Data,
        },
        F3dSetOtherModeHPayload p => new SetOtherModeHOpcodeCommand {
            Shift = p.Shift, Length = p.Length, Data = p.Data,
        },
        F3dNoop7Payload p => new NoopOpcodeCommand(p.Opcode.ToString()),
        F3dZeroNoop7Payload p => new NoopOpcodeCommand(p.Opcode.ToString()),
        _ => throw new ArgumentOutOfRangeException(
            nameof(packet.Opcode),
            packet.Opcode,
            null),
    };
  }

  private static SetTimgOpcodeCommand CreateSetTimg_(F3dSetTimgPayload p) {
    N64ImageParser.SplitN64ImageFormat(p.ImageFormatByte,
                                       out var colorFormat,
                                       out var bitSize);
    return new SetTimgOpcodeCommand {
        ColorFormat = colorFormat,
        BitsPerTexel = bitSize,
        TextureSegmentedAddress = p.TextureSegmentedAddress,
    };
  }

  public DisplayListType Type => DisplayListType.FAST3D;
}