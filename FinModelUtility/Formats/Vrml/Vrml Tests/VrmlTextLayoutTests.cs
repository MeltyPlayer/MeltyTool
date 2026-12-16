using System.Text;

using fin.image;
using fin.io;
using fin.model;
using fin.testing;

using NUnit.Framework;

using vrml.api;

using Assert = NUnit.Framework.Assert;

namespace vrml;

public sealed class VrmlTextLayoutTests {
  [Test]
  public void TestMinorJustifyPositionsMatchVrmlSpec() {
    FinImage.Initialize();

    var (firstFlatMinY, firstFlatMaxY) = ImportSingleTextYBounds_(
        """
        #VRML V2.0 utf8
        Shape {
          appearance Appearance {
            material Material {}
          }
          geometry Text {
            string [ "HHHH" ]
            fontStyle FontStyle {
              justify [ "BEGIN", "FIRST" ]
            }
          }
        }
        """);

    var (firstDescMinY, firstDescMaxY) = ImportSingleTextYBounds_(
        """
        #VRML V2.0 utf8
        Shape {
          appearance Appearance {
            material Material {}
          }
          geometry Text {
            string [ "HHpp" ]
            fontStyle FontStyle {
              justify [ "BEGIN", "FIRST" ]
            }
          }
        }
        """);

    Assert.That(firstFlatMaxY, Is.GreaterThan(0.5f));
    Assert.That(firstFlatMinY, Is.EqualTo(0f).Within(0.02f));
    Assert.That(firstDescMaxY, Is.EqualTo(firstFlatMaxY).Within(0.02f));
    Assert.That(firstDescMinY, Is.LessThan(-0.1f));

    var (beginMinY, beginMaxY) = ImportSingleTextYBounds_(
        """
        #VRML V2.0 utf8
        Shape {
          appearance Appearance {
            material Material {}
          }
          geometry Text {
            string [ "HHHH", "HHpp" ]
            fontStyle FontStyle {
              justify [ "MIDDLE", "BEGIN" ]
            }
          }
        }
        """);
    Assert.That(beginMaxY, Is.EqualTo(0f).Within(1e-5f));
    Assert.That(beginMinY, Is.LessThan(-1.5f));

    var (middleMinY, middleMaxY) = ImportSingleTextYBounds_(
        """
        #VRML V2.0 utf8
        Shape {
          appearance Appearance {
            material Material {}
          }
          geometry Text {
            string [ "HHHH", "HHpp" ]
            fontStyle FontStyle {
              justify [ "MIDDLE", "MIDDLE" ]
            }
          }
        }
        """);
    Assert.That(middleMaxY, Is.EqualTo(-middleMinY).Within(1e-5f));
    Assert.That(middleMaxY, Is.GreaterThan(0.75f));

    var (endMinY, endMaxY) = ImportSingleTextYBounds_(
        """
        #VRML V2.0 utf8
        Shape {
          appearance Appearance {
            material Material {}
          }
          geometry Text {
            string [ "HHHH", "HHpp" ]
            fontStyle FontStyle {
              justify [ "END", "END" ]
            }
          }
        }
        """);
    Assert.That(endMinY, Is.EqualTo(0f).Within(1e-5f));
    Assert.That(endMaxY, Is.GreaterThan(1.5f));
  }

  [Test]
  public void TestFontSizeScalesQuadLinearly() {
    FinImage.Initialize();

    var (minY1, maxY1) = ImportSingleTextYBounds_(
        """
        #VRML V2.0 utf8
        Shape {
          appearance Appearance {
            material Material {}
          }
          geometry Text {
            string [ "HHHH" ]
            fontStyle FontStyle {
              size 1.0
              justify [ "BEGIN", "BEGIN" ]
            }
          }
        }
        """);

    var (minY2, maxY2) = ImportSingleTextYBounds_(
        """
        #VRML V2.0 utf8
        Shape {
          appearance Appearance {
            material Material {}
          }
          geometry Text {
            string [ "HHHH" ]
            fontStyle FontStyle {
              size 2.0
              justify [ "BEGIN", "BEGIN" ]
            }
          }
        }
        """);

    Assert.That(maxY2 - minY2, Is.EqualTo((maxY1 - minY1) * 2f).Within(1e-5f));
  }

  [Test]
  public void TestConsecutiveLinesAdvanceByOneSizeUnit() {
    FinImage.Initialize();

    var (oneMinY, oneMaxY) = ImportSingleTextYBounds_(
        """
        #VRML V2.0 utf8
        Shape {
          appearance Appearance {
            material Material {}
          }
          geometry Text {
            string [ "HHHH" ]
            fontStyle FontStyle {
              family "SANS"
              size 1.5
            }
          }
        }
        """);

    var (twoMinY, twoMaxY) = ImportSingleTextYBounds_(
        """
        #VRML V2.0 utf8
        Shape {
          appearance Appearance {
            material Material {}
          }
          geometry Text {
            string [ "HHHH", "HHHH" ]
            fontStyle FontStyle {
              family "SANS"
              size 1.5
            }
          }
        }
        """);

    Assert.That((twoMaxY - twoMinY) - (oneMaxY - oneMinY),
                Is.EqualTo(1.5f).Within(0.02f));
  }

  [Test]
  public void TestAdventurelandTikiSignFitsWithinBackingBoard() {
    FinImage.Initialize();

    var goldensDir = GoldenAssert.GetRootGoldensDirectory(
        typeof(VrmlTextLayoutTests).Assembly);
    var wrlFile = goldensDir
        .AssertGetExistingSubdir("Adventureland/input")
        .AssertGetExistingFile("Adventureland.wrl");

    var model = new VrmlModelImporter().Import(
        new VrmlModelFileBundle { WrlFile = new FinFile(wrlFile.FullPath) });

    var checkedCount = 0;
    foreach (var mesh in model.Skin.Meshes) {
      foreach (var prim in mesh.Primitives) {
        var matName = prim.Material?.Name;
        if (matName is not ("Enchanted\nTiki Room" or "Under New Management")) {
          continue;
        }

        var min = new System.Numerics.Vector3(float.MaxValue);
        var max = new System.Numerics.Vector3(float.MinValue);
        foreach (var vtx in prim.Vertices) {
          var pos = vtx.LocalPosition;
          if (vtx.BoneWeights != null) {
            pos = System.Numerics.Vector3.Transform(
                pos,
                vtx.BoneWeights.Weights[0].Bone.Transform.WorldMatrix);
          }

          min = System.Numerics.Vector3.Min(min, pos);
          max = System.Numerics.Vector3.Max(max, pos);
        }

        Assert.That(min.Z, Is.GreaterThan(-32.5424f));
        Assert.That(max.Z, Is.LessThan(-24.684645f));
        Assert.That(min.Y, Is.GreaterThan(0.00015f));
        Assert.That(max.Y, Is.LessThan(4.418827f));
        ++checkedCount;
      }
    }

    Assert.That(checkedCount, Is.GreaterThanOrEqualTo(2));
  }

  [Test]
  public void TestEmptyTextAndEmptyJustifyDoNotThrow() {
    FinImage.Initialize();

    var model = ImportFromString_(
        """
        #VRML V2.0 utf8
        Group {
          children [
            Shape {
              appearance Appearance {
                material Material {}
              }
              geometry Text {
                string []
                fontStyle FontStyle {
                  justify []
                }
              }
            }
            Shape {
              appearance Appearance {
                material Material {}
              }
              geometry Text {
                string [ "Ok" ]
                fontStyle FontStyle {
                  justify [ "", "" ]
                }
              }
            }
          ]
        }
        """);
    Assert.That(model.Skin.Vertices, Is.Not.Empty);
  }

  [Test]
  public void TestFontStyleFamilyFallbackAndMaterialFields() {
    FinImage.Initialize();

    var model = ImportFromString_(
        """
        #VRML V2.0 utf8
        Group {
          children [
            Shape {
              appearance Appearance {
                material Material {
                  emissiveColor 1 0 0
                  specularColor 1 1 1
                  shininess 0.4
                }
              }
              geometry Text {
                string [ "Typewriter" ]
                fontStyle FontStyle {
                  family [ "NONEXISTENT", "TYPEWRITER" ]
                }
              }
            }
            Shape {
              geometry IndexedLineSet {
                coordIndex [ 0 1 -1 ]
                coord Coordinate {
                  point [ 0 0 0 1 1 0 ]
                }
              }
            }
          ]
        }
        """);

    Assert.That(model.Skin.Meshes.Count, Is.EqualTo(2));
    Assert.That(model.Skin.Meshes[1].Primitives.First().Type,
                Is.EqualTo(PrimitiveType.LINE_STRIP));
  }

  [Test]
  public void TestLengthAndMaxExtentConstrainLineWidths() {
    FinImage.Initialize();

    var model = ImportFromString_(
        """
        #VRML V2.0 utf8
        Shape {
          geometry Text {
            length [ 3.0 5.0 ]
            maxExtent 4.0
            string [ "Qwerty Uiop" "Asdf" ]
          }
        }
        """);

    var lineWidths = model.Skin.Meshes
                          .SelectMany(m => m.Primitives)
                          .Where(p => p.Vertices.Count >= 4)
                          .DistinctBy(p => p.Material)
                          .Select(p => p.Vertices.Max(v => v.LocalPosition.X) -
                                       p.Vertices.Min(v => v.LocalPosition.X))
                          .ToArray();

    Assert.That(lineWidths, Is.EqualTo(new[] { 3.0f, 4.0f }).Within(1e-4f));
  }

  [Test]
  public void TestSpacingVerticalAndDirectionFlags() {
    FinImage.Initialize();

    var verticalModel = ImportFromString_(
        """
        #VRML V2.0 utf8
        Shape {
          geometry Text {
            string [ "AB" "CD" ]
            fontStyle FontStyle {
              horizontal FALSE
              size 2
              spacing 0.5
            }
          }
        }
        """);

    var colMinXs = verticalModel.Skin.Meshes
                                .SelectMany(m => m.Primitives)
                                .Select(p => p.Vertices.Min(v => v.LocalPosition.X))
                                .Distinct()
                                .OrderBy(x => x)
                                .ToArray();
    Assert.That(colMinXs, Is.EqualTo(new[] { 0.0f, 1.0f }).Within(1e-4f));

    var rtlModel = ImportFromString_(
        """
        #VRML V2.0 utf8
        Shape {
          geometry Text {
            string [ "First" "Second" ]
            fontStyle FontStyle {
              leftToRight FALSE
              topToBottom FALSE
              spacing 2
              justify [ "BEGIN", "BEGIN" ]
            }
          }
        }
        """);

    var rtlVertices = rtlModel.Skin.Vertices;
    Assert.That(rtlVertices.Max(v => v.LocalPosition.X),
                Is.EqualTo(0f).Within(1e-4f));
    Assert.That(rtlVertices.Min(v => v.LocalPosition.X), Is.LessThan(-1f));
    Assert.That(rtlVertices.Min(v => v.LocalPosition.Y),
                Is.EqualTo(0f).Within(1e-4f));
    Assert.That(rtlVertices.Max(v => v.LocalPosition.Y), Is.GreaterThan(2f));
  }

  private static IModel ImportFromString_(string wrl) {
    using var stream = new MemoryStream(Encoding.UTF8.GetBytes(wrl));
    var (vrmlScene, definitions) = VrmlParser.Parse(stream);
    var wrlFile = new FinFile("_:\\test.wrl");
    return VrmlModelImporter.Import(
        vrmlScene,
        definitions,
        new VrmlModelFileBundle { WrlFile = wrlFile },
        []);
  }

  private static (float MinY, float MaxY) ImportSingleTextYBounds_(string wrl) {
    var model = ImportFromString_(wrl);

    var minY = float.MaxValue;
    var maxY = float.MinValue;
    foreach (var vtx in model.Skin.Vertices) {
      var y = vtx.LocalPosition.Y;
      minY = MathF.Min(minY, y);
      maxY = MathF.Max(maxY, y);
    }

    return (minY, maxY);
  }
}
