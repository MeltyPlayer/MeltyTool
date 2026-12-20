using System.IO;
using System.Linq;
using System.Reflection;

using fin.color;
using fin.data.lazy;
using fin.image;
using fin.image.formats;
using fin.image.util;
using fin.io;
using fin.model;
using fin.model.impl;
using fin.model.util;
using fin.shaders.glsl;
using fin.testing;

using gx;

using modl.api;
using modl.schema.modl.bw1.node;
using modl.schema.modl.common;

using NUnit.Framework;

using SixLabors.ImageSharp.PixelFormats;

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

  [Test]
  public void TestGetVertexColorFlagsDetectsOpaqueVsTranslucentAlpha() {
    var opaqueNode = new Bw1Node(0) { NodeId = 0 };
    opaqueNode.Colors.Add(FinColor.FromRgbaBytes(120, 180, 90, 255));
    var opaqueMesh = new BwMesh {
        TriangleStrips = [
            new BwTriangleStrip {
                VertexAttributeIndicesList = [
                    new BwVertexAttributeIndices {
                        Color0Index = 0,
                        TexCoordIndices = [],
                    },
                ],
            },
        ],
    };

    var (opaqueHasColors, opaqueHasAlpha) = ModlModelImporter.GetVertexColorFlags_(
        GameVersion.BW1,
        opaqueNode,
        opaqueMesh);
    Assert.Multiple(() => {
      Assert.That(opaqueHasColors, Is.True);
      Assert.That(opaqueHasAlpha, Is.False);
    });

    opaqueNode.Colors.Add(FinColor.FromRgbaBytes(120, 180, 90, 128));
    var alphaMesh = new BwMesh {
        TriangleStrips = [
            new BwTriangleStrip {
                VertexAttributeIndicesList = [
                    new BwVertexAttributeIndices {
                        Color0Index = 0,
                        TexCoordIndices = [],
                    },
                    new BwVertexAttributeIndices {
                        Color0Index = 1,
                        TexCoordIndices = [],
                    },
                ],
            },
        ],
    };

    var (alphaHasColors, alphaHasAlpha) = ModlModelImporter.GetVertexColorFlags_(
        GameVersion.BW1,
        opaqueNode,
        alphaMesh);
    Assert.Multiple(() => {
      Assert.That(alphaHasColors, Is.True);
      Assert.That(alphaHasAlpha, Is.True);
    });

    var hiddenNode = new Bw1Node(0) { NodeId = 32 };
    hiddenNode.Colors.Add(FinColor.FromRgbaBytes(120, 180, 90, 128));
    Assert.That(
        ModlModelImporter.GetVertexColorFlags_(
            GameVersion.BW1,
            hiddenNode,
            alphaMesh),
        Is.EqualTo((false, false)));
  }

  [Test]
  public void TestBw1MaskMaterialKeepsMaskAlphaCompareWithOpaqueVertexColors() {
    var model = ModelImpl.CreateForViewer();
    var maskImage = new Rgba32Image(PixelFormat.RGBA8888, 2, 2);
    using (var imgLock = maskImage.Lock()) {
      var pixels = imgLock.Pixels;
      pixels[0] = new Rgba32(255, 255, 255, 0);
      pixels[1] = new Rgba32(40, 80, 30, 255);
      pixels[2] = new Rgba32(40, 80, 30, 255);
      pixels[3] = new Rgba32(255, 255, 255, 0);
    }

    var lazyTextures = new LazyDictionary<ModlModelImporter.Bw1TextureKey, IReadOnlyTexture>(key => {
      var tex = model.MaterialManager.CreateTexture(maskImage);
      tex.Name = key.TextureName;
      return tex;
    });
    var gxBlending = new GxFixedFunctionBlending();

    var foliageKey = new ModlModelImporter.Bw1MaterialKey(
        Texture1: "FoliageMask",
        Texture2: "",
        MaterialColor: 0xFFFFFFFFu,
        WrapMode0: 0,
        WrapMode1: 0,
        BlendMode0: 4,
        ShaderCategory: 4,
        CullMode: 0,
        ReflectionEnable: false,
        LightingFlags: 0,
        HasVertexColors: true,
        HasVertexAlpha: false);
    var foliageMaterial = (IReadOnlyFixedFunctionMaterial)
        ModlModelImporter.CreateBw1FixedFunctionMaterial_(
            model,
            foliageKey,
            lazyTextures,
            gxBlending);

    Assert.Multiple(() => {
      Assert.That(foliageMaterial.GetTransparencyType(),
                  Is.EqualTo(TransparencyType.MASK));
      Assert.That(foliageMaterial.ColorSrcFactor, Is.EqualTo(BlendFactor.ONE));
      Assert.That(foliageMaterial.ColorDstFactor, Is.EqualTo(BlendFactor.ZERO));
      Assert.That(foliageMaterial.AlphaCompareType1,
                  Is.EqualTo(AlphaCompareType.Greater));
      Assert.That(foliageMaterial.AlphaReference1,
                  Is.EqualTo(GlslConstants.MIN_ALPHA_BEFORE_DISCARD_MASK));
    });

    var alphaKey = foliageKey with { HasVertexAlpha = true };
    var alphaMaterial = (IReadOnlyFixedFunctionMaterial)
        ModlModelImporter.CreateBw1FixedFunctionMaterial_(
            model,
            alphaKey,
            lazyTextures,
            gxBlending);

    Assert.Multiple(() => {
      Assert.That(alphaMaterial.GetTransparencyType(),
                  Is.EqualTo(TransparencyType.TRANSPARENT));
      Assert.That(alphaMaterial.ColorSrcFactor,
                  Is.EqualTo(BlendFactor.SRC_ALPHA));
      Assert.That(alphaMaterial.ColorDstFactor,
                  Is.EqualTo(BlendFactor.ONE_MINUS_SRC_ALPHA));
      Assert.That(alphaMaterial.AlphaReference1,
                  Is.EqualTo(GlslConstants.MIN_ALPHA_BEFORE_DISCARD_TRANSPARENT));
    });
  }
}
