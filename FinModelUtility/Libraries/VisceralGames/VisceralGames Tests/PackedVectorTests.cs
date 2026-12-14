using Assert = NUnit.Framework.Assert;

namespace visceral.api;

public sealed class PackedVectorTests {
  [Test]
  [TestCase(0b1000000010, ExpectedResult = -510)]
  [TestCase(0b1101010110, ExpectedResult = -170)]
  [TestCase(0b1110100111, ExpectedResult = -89)]
  [TestCase(0b1111010111, ExpectedResult = -41)]
  [TestCase(0b1111100001, ExpectedResult = -31)]
  [TestCase(0b0000011111, ExpectedResult = 31)]
  [TestCase(0b0000101010, ExpectedResult = 42)]
  [TestCase(0b0001011001, ExpectedResult = 89)]
  [TestCase(0b0111110110, ExpectedResult = 502)]
  [TestCase(0b0111111111, ExpectedResult = 511)]
  public int TestGetSignedValue(int value)
    =>PackedVectorUtil.GetSignedValue((uint) value, 10);

  [Test]
  public void TestExtractUNorm8x4NormalFromUInt32() {
    // Bytes: [AA, D4, D4, FF] -> (-0.333, 0.663, 0.663), |N| ~= 1
    var n = PackedVectorUtil.ExtractUNorm8x4NormalFromUInt32(0xFFD4D4AA);
    Assert.That(n.X, Is.EqualTo(0xAA / 127.5f - 1f).Within(1e-5f));
    Assert.That(n.Y, Is.EqualTo(0xD4 / 127.5f - 1f).Within(1e-5f));
    Assert.That(n.Z, Is.EqualTo(0xD4 / 127.5f - 1f).Within(1e-5f));
    Assert.That(n.Length(), Is.EqualTo(1f).Within(0.01f));
  }

  [Test]
  public void TestExtractUNorm8x4TangentFromUInt32() {
    var tPos = PackedVectorUtil.ExtractUNorm8x4TangentFromUInt32(0xFFB824C3);
    Assert.That(tPos.W, Is.EqualTo(1f));
    Assert.That(tPos.X, Is.EqualTo(0xC3 / 127.5f - 1f).Within(1e-5f));
    Assert.That(tPos.Y, Is.EqualTo(0x24 / 127.5f - 1f).Within(1e-5f));
    Assert.That(tPos.Z, Is.EqualTo(0xB8 / 127.5f - 1f).Within(1e-5f));

    var tNeg = PackedVectorUtil.ExtractUNorm8x4TangentFromUInt32(0x00016E82);
    Assert.That(tNeg.W, Is.EqualTo(-1f));
  }
}