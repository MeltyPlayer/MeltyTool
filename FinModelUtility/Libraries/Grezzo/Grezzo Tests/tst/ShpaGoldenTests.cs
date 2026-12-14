using System.Reflection;

using fin.io;
using fin.testing;

using grezzo.schema.shpa;

using schema.binary;

namespace grezzo;

public sealed class ShpaGoldenTests {
  [Test]
  [TestCaseSource(nameof(GetGoldenFiles_))]
  public Task TestExportsGoldenAsExpected(
      IReadOnlySystemFile goldenFile)
    => SchemaTesting.ReadsAndWritesIdentically<Shpa>(
        goldenFile,
        assertExactEndPositions: false);

  private static IReadOnlySystemFile[] GetGoldenFiles_() {
    var rootGoldenDirectory
        = GoldenAssert
          .GetRootGoldensDirectory(Assembly.GetExecutingAssembly())
          .AssertGetExistingSubdir("shpa");
    return rootGoldenDirectory.GetExistingSubdirs()
                              .SelectMany(dir => dir.GetExistingFiles())
                              .ToArray();
  }
}