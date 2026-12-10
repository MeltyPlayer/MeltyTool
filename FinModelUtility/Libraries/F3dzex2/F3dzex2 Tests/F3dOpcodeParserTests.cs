using System.Buffers.Binary;

using f3dzex2.io;

using NUnit.Framework;

using schema.binary;

using Assert = NUnit.Framework.Assert;

namespace f3dzex2.displaylist.opcodes.f3d;

public sealed class F3dOpcodeParserTests {
  [Test]
  public void TestParseSetOtherModeL() {
    var bytes = new byte[8];
    BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(0, 4), 0xB900031D);
    BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(4, 4), 0x004049D8);

    var cmd = ParseSingle_(bytes);

    Assert.That(cmd, Is.TypeOf<SetOtherModeLOpcodeCommand>());
    var typed = (SetOtherModeLOpcodeCommand) cmd;
    Assert.That(typed.Shift, Is.EqualTo(3));
    Assert.That(typed.Length, Is.EqualTo(29));
    Assert.That(typed.Data, Is.EqualTo(0x004049D8u));
  }

  [Test]
  public void TestParseSetOtherModeH() {
    var bytes = new byte[8];
    BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(0, 4), 0xBA001402);
    BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(4, 4), 0x00100000);

    var cmd = ParseSingle_(bytes);

    Assert.That(cmd, Is.TypeOf<SetOtherModeHOpcodeCommand>());
    var typed = (SetOtherModeHOpcodeCommand) cmd;
    Assert.That(typed.Shift, Is.EqualTo(20));
    Assert.That(typed.Length, Is.EqualTo(2));
    Assert.That(typed.Data, Is.EqualTo(0x00100000u));
  }

  [Test]
  public void TestParseSetPrimColor() {
    var bytes = new byte[8];
    BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(0, 4), 0xFA000000);
    BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(4, 4), 0x11223344);

    var cmd = ParseSingle_(bytes);

    Assert.That(cmd, Is.TypeOf<SetPrimColorOpcodeCommand>());
    var typed = (SetPrimColorOpcodeCommand) cmd;
    Assert.That(typed.R, Is.EqualTo(0x11));
    Assert.That(typed.G, Is.EqualTo(0x22));
    Assert.That(typed.B, Is.EqualTo(0x33));
    Assert.That(typed.A, Is.EqualTo(0x44));
  }

  private static IOpcodeCommand ParseSingle_(byte[] bytes) {
    var parser = new F3dOpcodeParser();
    using var br = new SchemaBinaryReader(bytes, Endianness.BigEndian);
    return parser.Parse(null!, null!, br);
  }
}
