using f3dzex2.io;

using schema.binary;


namespace f3dzex2.displaylist.opcodes.f3dzex2;

/// <summary>
///   Alternate version of F3dzex2 used for GameCube ports of N64 games (at the
///   very least used in Animal Crossing). Very similar to standard F3dzex2,
///   but with some slight changes that make them incompatible with each other.
/// </summary>
public sealed class DolphinF3dzex2OpcodeParser : IOpcodeParser {
  public IOpcodeCommand Parse(IReadOnlyN64Memory n64Memory,
                              IDisplayListReader dlr,
                              SchemaBinaryReader br) {
    var packet = new DolphinF3dzex2CommandPacket { Memory = n64Memory };
    packet.Read(br);
    return F3dzex2OpcodeParser.ToOpcodeCommand_(
        n64Memory,
        dlr,
        this,
        packet.Opcode,
        packet.Payload);
  }

  public DisplayListType Type => DisplayListType.F3DZEX2;
}