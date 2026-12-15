using NUnit.Framework;

using schema.binary;

using Assert = NUnit.Framework.Assert;
using GdlObject = gdl.schema.objects.Object;

namespace gdl;

public sealed class ObjectSchemaTests {
  [Test]
  public void TestZeroSubObjectCountDoesNotThrowAndHasNoSubObjects() {
    var bytes = new byte[64];
    using var br = new SchemaBinaryReader(bytes, Endianness.LittleEndian);
    var obj = br.ReadNew<GdlObject>();

    Assert.That(obj.SubObjectCount, Is.EqualTo(0u));
    Assert.That(obj.SubObjectsPast0, Is.Empty);
    Assert.That(obj.SubObjects, Is.Empty);
    Assert.That(obj.SubObjectModels, Is.Null);
  }

  [Test]
  public void TestSingleSubObjectCountYieldsOnlySubObject0() {
    var bytes = new byte[64];
    using (var bw = new BinaryWriter(new MemoryStream(bytes))) {
      bw.Write(1f);
      bw.Write(2f);
      bw.Write(0x409u);
      bw.Write(1u);
      bw.Write((ushort) 0);
      bw.Write((ushort) 7);
      bw.Write((short) 0);
      bw.Write((short) 0);
    }

    using var br = new SchemaBinaryReader(bytes, Endianness.LittleEndian);
    var obj = br.ReadNew<GdlObject>();

    Assert.That(obj.SubObjectCount, Is.EqualTo(1u));
    Assert.That(obj.SubObjectsPast0, Is.Empty);
    Assert.That(obj.SubObjects.Select(s => s.TextureIndex), Is.EqualTo([7]));
  }
}
