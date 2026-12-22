using System.Numerics;
using System.Reflection;
using System.Text;

using fin.io;
using fin.testing;

using level5.schema;

using schema.binary;

using Assert = Microsoft.VisualStudio.TestTools.UnitTesting.Assert;
using CollectionAssert = Microsoft.VisualStudio.TestTools.UnitTesting.CollectionAssert;

namespace level5;

public sealed class Level5SchemaTests {
  private static IReadOnlySystemDirectory GetProfessorLaytonInputDirectory_()
    => GoldenAssert
       .GetRootGoldensDirectory(Assembly.GetExecutingAssembly())
       .AssertGetExistingSubdir("xc")
       .AssertGetExistingSubdir("professor_layton")
       .AssertGetExistingSubdir("input");

  [Test]
  public void TestXcArchiveParsesWithResolvedSizesAndNameOffsets() {
    var xcFile = GetProfessorLaytonInputDirectory_()
        .AssertGetExistingFile("c101.xc");

    using var br = xcFile.OpenReadAsBinary(Endianness.LittleEndian);
    var xc = br.ReadNew<Xc>();

    Assert.AreEqual(51, xc.FilesByExtension[".mbn"].Count);
    Assert.AreEqual(10, xc.FilesByExtension[".prm"].Count);
    Assert.AreEqual(6, xc.FilesByExtension[".mtr"].Count);
    Assert.AreEqual(6, xc.FilesByExtension[".atr"].Count);
    Assert.AreEqual(1, xc.FilesByExtension[".bin"].Count);
  }

  [Test]
  public void TestMbnGoldenAndSyntheticRoundTrip() {
    var mbnFile = GetProfessorLaytonInputDirectory_()
                  .AssertGetExistingSubdir("c101")
                  .AssertGetExistingFile("000.mbn");

    using var br = mbnFile.OpenReadAsBinary(Endianness.LittleEndian);
    var goldenMbn = br.ReadNew<Mbn>();
    Assert.AreEqual(12, goldenMbn.InverseBindMatrix3x4.Length);
    Assert.AreEqual(12, goldenMbn.WorldBindMatrix3x4.Length);

    var ms = new MemoryStream(new byte[0xA8]);
    using (var bw = new SchemaBinaryWriter(Endianness.LittleEndian)) {
      bw.WriteUInt32(0x12345678);
      bw.WriteUInt32(0x87654321);
      bw.WriteInt32((int) (MbnBoneFlags.BillboardBit1 | MbnBoneFlags.UnknownBit2));
      bw.WriteVector3(new Vector3(1, 2, 3));
      for (var i = 0; i < 9; i++) {
        bw.WriteSingle(i + 10);
      }
      bw.WriteVector3(new Vector3(4, 5, 6));
      for (var i = 0; i < 12; i++) {
        bw.WriteSingle(100 + i);
      }
      for (var i = 0; i < 12; i++) {
        bw.WriteSingle(200 + i);
      }
      bw.CompleteAndCopyTo(ms);
    }

    ms.Position = 0;
    using var synthBr = new SchemaBinaryReader(ms, Endianness.LittleEndian);
    var mbn = synthBr.ReadNew<Mbn>();

    Assert.AreEqual(MbnBoneFlags.BillboardBit1 | MbnBoneFlags.UnknownBit2,
                    mbn.Flags);
    Assert.AreEqual(MbnBillboardMode.AxisConstrained, mbn.BillboardMode);
    for (var i = 0; i < 12; i++) {
      Assert.AreEqual(100f + i, mbn.InverseBindMatrix3x4[i]);
      Assert.AreEqual(200f + i, mbn.WorldBindMatrix3x4[i]);
    }

    var roundTripMs = new MemoryStream();
    using (var roundTripBw = new SchemaBinaryWriter(Endianness.LittleEndian)) {
      mbn.Write(roundTripBw);
      roundTripBw.CompleteAndCopyTo(roundTripMs);
    }
    CollectionAssert.AreEqual(ms.ToArray(), roundTripMs.ToArray());
  }

  private static readonly int[] EXPECTED_LUT_ENABLED_FLAGS_ = [1, 0, 1];
  private static readonly int[] EXPECTED_LUT_SCALES_
      = [20, 21, 22, 23, 24, 25, 26];
  private static readonly uint[] EXPECTED_LIGHTING_CONFIG_FLAGS_
      = [1, 2, 3, 4, 5, 6, 7, 8];

  [Test]
  public void TestMtrGoldenAndSyntheticFields() {
    var mtrFile = GetProfessorLaytonInputDirectory_()
                  .AssertGetExistingSubdir("c101")
                  .AssertGetExistingFile("000.mtr");

    var goldenMtr = new Mtr(mtrFile);
    Assert.AreEqual(3, goldenMtr.LutEnabledFlags.Length);
    Assert.AreEqual(7, goldenMtr.LutScales.Length);
    Assert.AreEqual(8, goldenMtr.LutConfigWords.Length);

    var bodyStream = new MemoryStream();
    using (var bodyBw = new SchemaBinaryWriter(Endianness.LittleEndian)) {
      for (var i = 0; i < 7; i++) {
        bodyBw.WriteInt32(i);
      }
      bodyBw.WriteInt32(1);
      bodyBw.WriteInt32(0);
      bodyBw.WriteInt32(1);
      for (var i = 0; i < 7; i++) {
        bodyBw.WriteInt32(i + 10);
      }
      for (var i = 0; i < 7; i++) {
        bodyBw.WriteInt32(i + 20);
      }
      for (var i = 0; i < 7; i++) {
        bodyBw.WriteInt32(0);
      }
      bodyBw.WriteInt32(0x1B);

      bodyBw.WriteVector3(new Vector3(0.1f, 0.2f, 0.3f));
      bodyBw.WriteVector3(new Vector3(0.4f, 0.5f, 0.6f));
      bodyBw.WriteVector3(new Vector3(0.7f, 0.8f, 0.9f));
      bodyBw.WriteVector3(new Vector3(1.0f, 1.1f, 1.2f));
      bodyBw.WriteVector3(new Vector3(1.3f, 1.4f, 1.5f));

      bodyBw.WriteUInt32(5);
      bodyBw.WriteInt32(1);
      for (uint i = 0; i < 8; i++) {
        bodyBw.WriteUInt32(i + 1);
      }
      bodyBw.WriteUInt32(0xCAFEBABEu);
      bodyBw.CompleteAndCopyTo(bodyStream);
    }

    var bodyBytes = bodyStream.ToArray();
    var fileStream = new MemoryStream();
    using (var fileBw = new SchemaBinaryWriter(Endianness.LittleEndian)) {
      fileBw.WriteString("MTRC00");
      fileBw.WriteUInt16(0);
      fileBw.WriteUInt16(0x18);
      for (var i = 0; i < 7; i++) {
        fileBw.WriteUInt16(0);
      }
      // Level5 NOT_COMPRESSED header: (decompressedLength << 3) | 0
      fileBw.WriteUInt32((uint) (bodyBytes.Length << 3));
      fileBw.WriteBytes(bodyBytes);
      fileBw.CompleteAndCopyTo(fileStream);
    }

    var mtr = new Mtr(fileStream.ToArray());
    CollectionAssert.AreEqual(EXPECTED_LUT_ENABLED_FLAGS_, mtr.LutEnabledFlags);
    CollectionAssert.AreEqual(EXPECTED_LUT_SCALES_, mtr.LutScales);
    Assert.AreEqual(0x1Bu, mtr.FresnelSelectorBits);
    Assert.AreEqual(5u, mtr.LightEnvConfig);
    Assert.IsTrue(mtr.LightingConfigFlag);
    CollectionAssert.AreEqual(EXPECTED_LIGHTING_CONFIG_FLAGS_,
                              mtr.LightingConfigFlags);
    Assert.AreEqual(0xCAFEBABEu, mtr.MaterialHash);
  }

  [Test]
  public void TestAtrPrmMtn2AndResGoldens() {
    var c101Dir = GetProfessorLaytonInputDirectory_()
        .AssertGetExistingSubdir("c101");

    var atr = new Atr(c101Dir.AssertGetExistingFile("000.atr"));
    Assert.AreEqual((ushort) 0, atr.Reserved02);
    Assert.IsNull(atr.Unknown08);
    Assert.IsNull(atr.Unknown0C);
    Assert.IsNull(atr.Unknown0E);
    Assert.IsNull(atr.Unknown20);

    var prm = new Prm(c101Dir.AssertGetExistingFile("000.prm"));
    Assert.IsTrue(prm.Vertices.Count > 0);
    Assert.IsTrue(prm.Triangles.Count > 0);
    Assert.AreEqual(4, prm.AnimationReferenceHashes.Length);

    var res = new Resource(c101Dir.AssertGetExistingFile("RES.bin"));
    Assert.IsTrue(res.TextureNames.Count > 0);
    Assert.IsTrue(res.Materials.Count > 0);

    var mtn2File = GetProfessorLaytonInputDirectory_()
                   .AssertGetExistingSubdir("c101_ma")
                   .AssertGetExistingFile("000.mtn2");
    var mtn2 = new Mtn2();
    mtn2.Open(mtn2File);
    Assert.IsTrue(mtn2.Anim.TransformNodes.Count > 0);
  }

  [Test]
  public void TestLutParsesHeaderAndValuesIgnoringPadding() {
    var ms = new MemoryStream();
    using (var bw = new SchemaBinaryWriter(Endianness.LittleEndian)) {
      bw.WriteBytes(Encoding.ASCII.GetBytes("LUTC00"));
      bw.WriteUInt16(0);
      bw.WriteByte(0x01); // FormatFlags
      bw.WriteByte(0xAA); // padding byte +0x09
      bw.WriteUInt16(0x10); // DataOffset
      bw.WriteUInt32(0);

      // Uncompressed header: (byteLength << 3) | 0
      bw.WriteUInt32((uint) (Lut.SAMPLE_COUNT * sizeof(float)) << 3);
      for (var i = 0; i < Lut.SAMPLE_COUNT; i++) {
        bw.WriteSingle(i);
      }
      bw.CompleteAndCopyTo(ms);
    }

    var lut = Lut.Parse(ms.ToArray());
    Assert.AreEqual((byte) 0x01, lut.FormatFlags);
    Assert.AreEqual((ushort) 0x10, lut.DataOffset);
    Assert.AreEqual(Lut.SAMPLE_COUNT, lut.Values.Length);
    Assert.AreEqual(0f, lut.Values[0]);
    Assert.AreEqual(255f, lut.Values[255]);
  }
}
