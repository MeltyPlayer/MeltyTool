using System.Reflection;

using fin.image;
using fin.image.formats;
using fin.io;
using fin.testing;

using SixLabors.ImageSharp.PixelFormats;

using Assert = Microsoft.VisualStudio.TestTools.UnitTesting.Assert;

namespace fin.picross.solver;

public sealed class PicrossSolverGoldenTests {
  [Test]
  [TestCaseSource(nameof(GetGoldenFilesForMarioPicross1_))]
  public void TestPicrossSolverForMariosPicross1(
      IReadOnlySystemFile goldenPicrossFile)
    => this.AssertGolden(goldenPicrossFile);

  [Test]
  [TestCaseSource(nameof(GetGoldenFilesForMarioPicross2_))]
  public void TestPicrossSolverForMariosPicross2(
      IReadOnlySystemFile goldenPicrossFile)
    => this.AssertGolden(goldenPicrossFile);

  private static IReadOnlySystemFile[] GetGoldenFilesForMarioPicross1_()
    => GetGoldenFilesForGame_("marios_picross_1");

  private static IReadOnlySystemFile[] GetGoldenFilesForMarioPicross2_()
    => GetGoldenFilesForGame_("marios_picross_2");

  private static IReadOnlySystemFile[] GetGoldenFilesForGame_(string name)
    => GoldenAssert
       .GetRootGoldensDirectory(Assembly.GetExecutingAssembly())
       .AssertGetExistingSubdir(name)
       .GetExistingFiles()
       .ToArray();

  public void AssertGolden(IReadOnlySystemFile goldenPicrossFile) {
    var picrossDefinition = PicrossDefinition.FromImageFile(goldenPicrossFile);

    new PicrossSolver().Solve(picrossDefinition, out var finalBoardState);

    Assert.AreEqual(PicrossCompletionState.CORRECT,
                    finalBoardState.GetCompletionState());
  }
}