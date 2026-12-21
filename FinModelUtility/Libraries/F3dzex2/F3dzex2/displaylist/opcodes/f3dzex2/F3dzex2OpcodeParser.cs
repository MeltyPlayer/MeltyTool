using System;

using f3dzex2.image;
using f3dzex2.io;

using schema.binary;


namespace f3dzex2.displaylist.opcodes.f3dzex2;

public sealed class F3dzex2OpcodeParser : IOpcodeParser {
  public IOpcodeCommand Parse(IReadOnlyN64Memory n64Memory,
                              IDisplayListReader dlr,
                              SchemaBinaryReader br) {
    var packet = new F3dzex2CommandPacket { Memory = n64Memory };
    packet.Read(br);
    return ToOpcodeCommand_(n64Memory, dlr, this, packet.Opcode, packet.Payload);
  }

  internal static IOpcodeCommand ToOpcodeCommand_(
      IReadOnlyN64Memory n64Memory,
      IDisplayListReader dlr,
      IOpcodeParser parser,
      F3dzex2Opcode opcode,
      object? payload)
    => payload switch {
        F3dzex2Noop7Payload p => new NoopOpcodeCommand(p.Opcode.ToString()),
        F3dzex2Noop15Payload p => new NoopOpcodeCommand(p.Opcode.ToString()),
        F3dzex2Noop23Payload p => new NoopOpcodeCommand(p.Opcode.ToString()),
        DlPayload p => new DlOpcodeCommand {
            SegmentedAddress = p.Address,
            PossibleBranches =
                dlr.ReadPossibleDisplayLists(n64Memory, parser, p.Address),
            PushCurrentDlToStack = p.PushFlag == 0,
        },
        EndDl7Payload => new EndDlOpcodeCommand(),
        F3dzex2VtxPayload p => new VtxOpcodeCommand {
            IndexToBeginStoringVertices = p.IndexToBeginStoringVertices,
            Vertices = p.Vertices,
        },
        F3dzex2Tri1Payload p => p.Command,
        F3dzex2Tri2Payload p => p.Command,
        F3dzex2TexturePayload p => p.Command,
        F3dzex2PopMtxPayload p => new PopMtxOpcodeCommand {
            NumberOfMatrices = p.RawByteCount / 64,
        },
        SetCombinePayload p => p.Command,
        F3dzex2SetTimgPayload p => CreateSetTimg_(p),
        SetTilePayload p => p.Command,
        PrimColorPayload p => new SetPrimColorOpcodeCommand {
            R = p.R, G = p.G, B = p.B, A = p.A,
        },
        EnvColorSkip3RgbaPayload p => new SetEnvColorOpcodeCommand {
            R = p.R, G = p.G, B = p.B, A = p.A,
        },
        SetTileSizePayload p => p.Command,
        LoadBlockPayload p => p.Command,
        F3dzex2GeomModePayload p => new GeometryModeOpcodeCommand {
            FlagsToDisable = (GeometryMode) (~p.RawClearMask & 0xFFFFFF),
            FlagsToEnable = (GeometryMode) p.SetMask,
        },
        F3dzex2MtxPayload p => new MtxOpcodeCommand {
            Params = (byte) (p.RawParams ^ 0x01),
            RamAddress = p.RamAddress,
        },
        F3dzex2LoadTlutPayload p => p.Command,
        DolphinLoadTlutPayload p => p.Command,
        ModifyVtxPayload => new ModifyVtxOpcodeCommand(),
        F3dzex2SetOtherModeLPayload p => p.Command,
        F3dzex2SetOtherModeHPayload p => p.Command,
        LoadTilePayload p => p.Command,
        _ => throw new ArgumentOutOfRangeException(nameof(opcode), opcode, null),
    };

  private static SetTimgOpcodeCommand CreateSetTimg_(F3dzex2SetTimgPayload p) {
    N64ImageParser.SplitN64ImageFormat(p.ImageFormatByte,
                                       out var colorFormat,
                                       out var bitSize);
    return new SetTimgOpcodeCommand {
        ColorFormat = colorFormat,
        BitsPerTexel = bitSize,
        Width = (ushort) (p.Args + 1),
        TextureSegmentedAddress = p.TextureSegmentedAddress,
    };
  }

  public DisplayListType Type => DisplayListType.F3DZEX2;
}