using sysdolphin.schema.melee;

using Assert = NUnit.Framework.Assert;

namespace sysdolphin;

public sealed class MeleeCostumeUtilTests {
  [Test]
  [TestCase("PlPeNr", 0)]
  [TestCase("PlPeYe", 1)]
  [TestCase("PlPeWh", 2)]
  [TestCase("PlPeBu", 3)]
  [TestCase("PlPeGr", 4)]
  [TestCase("PlPcNr", 0)]
  [TestCase("PlPcRe", 1)]
  [TestCase("PlPcBu", 2)]
  [TestCase("PlPcGr", 3)]
  [TestCase("PlPkBu", 2)]
  [TestCase("PlMrGr", 0)]
  public void TestGetCostumeIndex(string datName, int expectedIndex)
    => Assert.That(MeleeCostumeUtil.GetCostumeIndex(datName),
                   Is.EqualTo(expectedIndex));

  [Test]
  [TestCase("PlKbYeCpMt", "Mt")]
  [TestCase("PlKbNrCpDk", "Dk")]
  [TestCase("PlKbCpMt", null)]
  [TestCase("PlKbYe", null)]
  public void TestTryGetKirbyCopyVictimSuffix(
      string datName,
      string? expectedVictim)
    => Assert.That(MeleeCostumeUtil.TryGetKirbyCopyVictimSuffix(datName),
                   Is.EqualTo(expectedVictim));
}

