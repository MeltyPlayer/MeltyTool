using schema.binary;
using schema.binary.attributes;

namespace sm64ds.schema.gx;

public enum PolygonType {
  TRIANGLES,
  QUADS,
  TRIANGLE_STRIP,
  QUAD_STRIP,
}

[BinarySchema]
public sealed partial class OpcodeStream : IBinaryDeserializable {
  [RUntilEof]
  public List<OpcodePacket> Packets { get; } = [];
}

[BinarySchema]
public sealed partial class OpcodePacket : IBinaryDeserializable {
  public OpcodeType Opcode0 { get; set; }
  public OpcodeType Opcode1 { get; set; }
  public OpcodeType Opcode2 { get; set; }
  public OpcodeType Opcode3 { get; set; }

  [SwitchOn(nameof(Opcode0))]
  [SwitchCase(OpcodeType.NOOP, typeof(NoopOpcode))]
  [SwitchCaseRange(OpcodeType.MATRIX_UNK_0x10, OpcodeType.MATRIX_UNK_0x13, typeof(UnhandledOpcode))]
  [SwitchCase(OpcodeType.MATRIX_RESTORE, typeof(MatrixRestoreOpcode))]
  [SwitchCaseRange(OpcodeType.MATRIX_UNK_0x15, OpcodeType.MATRIX_UNK_0x1C, typeof(UnhandledOpcode))]
  [SwitchCase(OpcodeType.COLOR, typeof(ColorOpcode))]
  [SwitchCase(OpcodeType.NORMAL, typeof(NormalOpcode))]
  [SwitchCase(OpcodeType.TEXCOORD, typeof(TexCoordOpcode))]
  [SwitchCase(OpcodeType.VERTEX_0x23, typeof(Vertex0x23Opcode))]
  [SwitchCase(OpcodeType.VERTEX_0x24, typeof(Vertex0x24Opcode))]
  [SwitchCase(OpcodeType.VERTEX_0x25, typeof(Vertex0x25Opcode))]
  [SwitchCase(OpcodeType.VERTEX_0x26, typeof(Vertex0x26Opcode))]
  [SwitchCase(OpcodeType.VERTEX_0x27, typeof(Vertex0x27Opcode))]
  [SwitchCase(OpcodeType.VERTEX_0x28, typeof(Vertex0x28Opcode))]
  [SwitchCaseRange(OpcodeType.UNK_0x29, OpcodeType.UNK_0x2B, typeof(UnhandledOpcode))]
  [SwitchCaseRange(OpcodeType.LIGHTING_UNK_0x30, OpcodeType.LIGHTING_UNK_0x34, typeof(UnhandledOpcode))]
  [SwitchCase(OpcodeType.BEGIN_VERTEX_LIST, typeof(BeginVertexListOpcode))]
  [SwitchCase(OpcodeType.END_VERTEX_LIST, typeof(EndVertexListOpcode))]
  [SwitchCase(typeof(UnhandledOpcode), OpcodeType.UNK_0x50, OpcodeType.UNK_0x60)]
  [SwitchCaseRange(OpcodeType.UNK_0x70, OpcodeType.UNK_0x72, typeof(UnhandledOpcode))]
  public IOpcode Command0 { get; private set; }

  [SwitchOn(nameof(Opcode1))]
  [SwitchCase(OpcodeType.NOOP, typeof(NoopOpcode))]
  [SwitchCaseRange(OpcodeType.MATRIX_UNK_0x10, OpcodeType.MATRIX_UNK_0x13, typeof(UnhandledOpcode))]
  [SwitchCase(OpcodeType.MATRIX_RESTORE, typeof(MatrixRestoreOpcode))]
  [SwitchCaseRange(OpcodeType.MATRIX_UNK_0x15, OpcodeType.MATRIX_UNK_0x1C, typeof(UnhandledOpcode))]
  [SwitchCase(OpcodeType.COLOR, typeof(ColorOpcode))]
  [SwitchCase(OpcodeType.NORMAL, typeof(NormalOpcode))]
  [SwitchCase(OpcodeType.TEXCOORD, typeof(TexCoordOpcode))]
  [SwitchCase(OpcodeType.VERTEX_0x23, typeof(Vertex0x23Opcode))]
  [SwitchCase(OpcodeType.VERTEX_0x24, typeof(Vertex0x24Opcode))]
  [SwitchCase(OpcodeType.VERTEX_0x25, typeof(Vertex0x25Opcode))]
  [SwitchCase(OpcodeType.VERTEX_0x26, typeof(Vertex0x26Opcode))]
  [SwitchCase(OpcodeType.VERTEX_0x27, typeof(Vertex0x27Opcode))]
  [SwitchCase(OpcodeType.VERTEX_0x28, typeof(Vertex0x28Opcode))]
  [SwitchCaseRange(OpcodeType.UNK_0x29, OpcodeType.UNK_0x2B, typeof(UnhandledOpcode))]
  [SwitchCaseRange(OpcodeType.LIGHTING_UNK_0x30, OpcodeType.LIGHTING_UNK_0x34, typeof(UnhandledOpcode))]
  [SwitchCase(OpcodeType.BEGIN_VERTEX_LIST, typeof(BeginVertexListOpcode))]
  [SwitchCase(OpcodeType.END_VERTEX_LIST, typeof(EndVertexListOpcode))]
  [SwitchCase(typeof(UnhandledOpcode), OpcodeType.UNK_0x50, OpcodeType.UNK_0x60)]
  [SwitchCaseRange(OpcodeType.UNK_0x70, OpcodeType.UNK_0x72, typeof(UnhandledOpcode))]
  public IOpcode Command1 { get; private set; }

  [SwitchOn(nameof(Opcode2))]
  [SwitchCase(OpcodeType.NOOP, typeof(NoopOpcode))]
  [SwitchCaseRange(OpcodeType.MATRIX_UNK_0x10, OpcodeType.MATRIX_UNK_0x13, typeof(UnhandledOpcode))]
  [SwitchCase(OpcodeType.MATRIX_RESTORE, typeof(MatrixRestoreOpcode))]
  [SwitchCaseRange(OpcodeType.MATRIX_UNK_0x15, OpcodeType.MATRIX_UNK_0x1C, typeof(UnhandledOpcode))]
  [SwitchCase(OpcodeType.COLOR, typeof(ColorOpcode))]
  [SwitchCase(OpcodeType.NORMAL, typeof(NormalOpcode))]
  [SwitchCase(OpcodeType.TEXCOORD, typeof(TexCoordOpcode))]
  [SwitchCase(OpcodeType.VERTEX_0x23, typeof(Vertex0x23Opcode))]
  [SwitchCase(OpcodeType.VERTEX_0x24, typeof(Vertex0x24Opcode))]
  [SwitchCase(OpcodeType.VERTEX_0x25, typeof(Vertex0x25Opcode))]
  [SwitchCase(OpcodeType.VERTEX_0x26, typeof(Vertex0x26Opcode))]
  [SwitchCase(OpcodeType.VERTEX_0x27, typeof(Vertex0x27Opcode))]
  [SwitchCase(OpcodeType.VERTEX_0x28, typeof(Vertex0x28Opcode))]
  [SwitchCaseRange(OpcodeType.UNK_0x29, OpcodeType.UNK_0x2B, typeof(UnhandledOpcode))]
  [SwitchCaseRange(OpcodeType.LIGHTING_UNK_0x30, OpcodeType.LIGHTING_UNK_0x34, typeof(UnhandledOpcode))]
  [SwitchCase(OpcodeType.BEGIN_VERTEX_LIST, typeof(BeginVertexListOpcode))]
  [SwitchCase(OpcodeType.END_VERTEX_LIST, typeof(EndVertexListOpcode))]
  [SwitchCase(typeof(UnhandledOpcode), OpcodeType.UNK_0x50, OpcodeType.UNK_0x60)]
  [SwitchCaseRange(OpcodeType.UNK_0x70, OpcodeType.UNK_0x72, typeof(UnhandledOpcode))]
  public IOpcode Command2 { get; private set; }

  [SwitchOn(nameof(Opcode3))]
  [SwitchCase(OpcodeType.NOOP, typeof(NoopOpcode))]
  [SwitchCaseRange(OpcodeType.MATRIX_UNK_0x10, OpcodeType.MATRIX_UNK_0x13, typeof(UnhandledOpcode))]
  [SwitchCase(OpcodeType.MATRIX_RESTORE, typeof(MatrixRestoreOpcode))]
  [SwitchCaseRange(OpcodeType.MATRIX_UNK_0x15, OpcodeType.MATRIX_UNK_0x1C, typeof(UnhandledOpcode))]
  [SwitchCase(OpcodeType.COLOR, typeof(ColorOpcode))]
  [SwitchCase(OpcodeType.NORMAL, typeof(NormalOpcode))]
  [SwitchCase(OpcodeType.TEXCOORD, typeof(TexCoordOpcode))]
  [SwitchCase(OpcodeType.VERTEX_0x23, typeof(Vertex0x23Opcode))]
  [SwitchCase(OpcodeType.VERTEX_0x24, typeof(Vertex0x24Opcode))]
  [SwitchCase(OpcodeType.VERTEX_0x25, typeof(Vertex0x25Opcode))]
  [SwitchCase(OpcodeType.VERTEX_0x26, typeof(Vertex0x26Opcode))]
  [SwitchCase(OpcodeType.VERTEX_0x27, typeof(Vertex0x27Opcode))]
  [SwitchCase(OpcodeType.VERTEX_0x28, typeof(Vertex0x28Opcode))]
  [SwitchCaseRange(OpcodeType.UNK_0x29, OpcodeType.UNK_0x2B, typeof(UnhandledOpcode))]
  [SwitchCaseRange(OpcodeType.LIGHTING_UNK_0x30, OpcodeType.LIGHTING_UNK_0x34, typeof(UnhandledOpcode))]
  [SwitchCase(OpcodeType.BEGIN_VERTEX_LIST, typeof(BeginVertexListOpcode))]
  [SwitchCase(OpcodeType.END_VERTEX_LIST, typeof(EndVertexListOpcode))]
  [SwitchCase(typeof(UnhandledOpcode), OpcodeType.UNK_0x50, OpcodeType.UNK_0x60)]
  [SwitchCaseRange(OpcodeType.UNK_0x70, OpcodeType.UNK_0x72, typeof(UnhandledOpcode))]
  public IOpcode Command3 { get; private set; }
}

public sealed class OpcodeReader {
  public static IOpcode[] ReadOpcodes(IBinaryReader br) {
    var packets = br.ReadNew<OpcodeStream>().Packets;
    var opcodes = new IOpcode[packets.Count * 4];
    for (var i = 0; i < packets.Count; ++i) {
      var packet = packets[i];
      var offset = i * 4;
      opcodes[offset + 0] = packet.Command0;
      opcodes[offset + 1] = packet.Command1;
      opcodes[offset + 2] = packet.Command2;
      opcodes[offset + 3] = packet.Command3;
    }
    return opcodes;
  }
}