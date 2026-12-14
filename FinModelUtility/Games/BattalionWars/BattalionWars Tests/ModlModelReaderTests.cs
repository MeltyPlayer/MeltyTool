using System.IO;
using System.Linq;
using System.Reflection;

using fin.image.util;
using fin.io;
using fin.model;
using fin.model.util;
using fin.shaders.glsl;
using fin.testing;

using modl.api;

using NUnit.Framework;

using Assert = NUnit.Framework.Assert;

namespace modl;

public sealed class ModlModelReaderTests {
  [Test]
  public void TestTvetMaskMaterialDisablesBlendingAndUsesMaskAlphaCompare() {
    var inputDir =
        GoldenAssert
            .GetRootGoldensDirectory(Assembly.GetExecutingAssembly())
            .AssertGetExistingSubdir("modl/battalion_wars_1/TVET/input");

    var bundle = new ModlModelFileBundle {
        GameVersion = GameVersion.BW1,
        ModlFile = inputDir.GetFilesWithFileType(".modl").Single(),
        AnimFiles = [],
    };

    var model = new ModlModelImporter().Import(bundle);
    var tvetTexMaterial = model.MaterialManager
                               .All
                               .OfType<IReadOnlyFixedFunctionMaterial>()
                               .Single(m => m.Name == "TVettex");

    Assert.Multiple(() => {
      Assert.That(tvetTexMaterial.GetTransparencyType(),
                  Is.EqualTo(TransparencyType.MASK));
      Assert.That(tvetTexMaterial.ColorSrcFactor, Is.EqualTo(BlendFactor.ONE));
      Assert.That(tvetTexMaterial.ColorDstFactor, Is.EqualTo(BlendFactor.ZERO));
      Assert.That(tvetTexMaterial.AlphaCompareType1,
                  Is.EqualTo(AlphaCompareType.Greater));
      Assert.That(tvetTexMaterial.AlphaReference1,
                  Is.EqualTo(GlslConstants.MIN_ALPHA_BEFORE_DISCARD_MASK));
    });
  }

  [Test]
  public void TestCaseInsensitiveTexrLookupMatchesMismatchedCase() {
    var inputDir =
        GoldenAssert
            .GetRootGoldensDirectory(Assembly.GetExecutingAssembly())
            .AssertGetExistingSubdir("modl/battalion_wars_1/TVET/input");

    var tempRoot = Path.Combine(
        Path.GetTempPath(),
        $"bw_texr_case_{Guid.NewGuid():N}");
    try {
      var tempLevelDir = Path.Combine(tempRoot, "level");
      Directory.CreateDirectory(tempLevelDir);

      var modlSrc = inputDir.GetFilesWithFileType(".modl").Single();
      var modlDst = Path.Combine(tempLevelDir, modlSrc.Name.ToString());
      File.Copy(modlSrc.FullPath, modlDst);

      foreach (var texrSrc in inputDir.GetFilesWithFileType(".texr")) {
        // Flip case so exact ordinal dictionary lookup would fail.
        var flippedName = texrSrc.NameWithoutExtension.ToString().ToUpperInvariant() +
                          ".texr";
        File.Copy(texrSrc.FullPath, Path.Combine(tempLevelDir, flippedName));
      }

      var bundle = new ModlModelFileBundle {
          GameVersion = GameVersion.BW1,
          ModlFile = new FinFile(modlDst),
          AnimFiles = [],
      };

      var model = new ModlModelImporter().Import(bundle);
      var tvetTex = model.MaterialManager
                         .Textures
                         .Single(t => t.Name == "TVettex");

      Assert.That(tvetTex.Image.Width, Is.EqualTo(256));
      Assert.That(tvetTex.Image.Height, Is.EqualTo(256));
    } finally {
      if (Directory.Exists(tempRoot)) {
        Directory.Delete(tempRoot, recursive: true);
      }
    }
  }
}
