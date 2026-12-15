using System;
using System.Drawing;

using fin.image;
using fin.image.util;
using fin.language.equations.fixedFunction;
using fin.model;

using NUnit.Framework;

using Assert = Microsoft.VisualStudio.TestTools.UnitTesting.Assert;

namespace fin.shaders.glsl.source;

public sealed class FixedFunctionShaderSourceGlslTests {
  [Test]
  public void TestWithNothing()
    => AssertGlsl_(
        default,
        (m, t) => CreateFixedFunctionMaterial_(m, t, false, false, false),
        $$"""
          {{GlslConstants.FRAGMENT_HEADER_WITH_TEXTURES}}

          out vec4 fragColor;

          void main() {
            vec3 colorComponent = vec3(1.0);
          
            float alphaComponent = 1.0;
          
            fragColor = vec4(colorComponent, 1);
          }
          """);

  [Test]
  public void TestWithVertexColorOnly()
    => AssertGlsl_(
        new MockMaterialOptions { WithColors = true, },
        (m, t) => CreateFixedFunctionMaterial_(m, t, false, false, true),
        $$"""
          {{GlslConstants.FRAGMENT_HEADER_WITH_TEXTURES}}

          in vec4 vertexColor0;

          out vec4 fragColor;

          void main() {
            vec3 colorComponent = vertexColor0.rgb;
          
            float alphaComponent = vertexColor0.a;
          
            fragColor = vec4(colorComponent, alphaComponent);
          }
          """);

  [Test]
  public void TestWithTextureOnly()
    => AssertGlsl_(
        new MockMaterialOptions { WithUvs = true, },
        (m, t) => {
          CreateFixedFunctionMaterial_(m, t, false, true, false);
          m.SetAlphaCompare(AlphaOp.Or,
                            AlphaCompareType.Greater,
                            .95f,
                            AlphaCompareType.Never,
                            0);
        },
        $$"""
          {{GlslConstants.FRAGMENT_HEADER_WITH_TEXTURES}}

          uniform sampler2D texture0;

          in vec2 uv0;

          out vec4 fragColor;

          void main() {
            vec3 colorComponent = texture(texture0, uv0).rgb;
          
            float alphaComponent = texture(texture0, uv0).a;
          
            fragColor = vec4(colorComponent, alphaComponent);
          
            if (!(alphaComponent > 0.95)) {
              discard;
            }
          }
          """);

  [Test]
  public void TestWithLightingAndTextureAndVertexColor()
    => AssertGlsl_(
        new MockMaterialOptions {
            WithNormals = true,
            WithColors = true,
            WithUvs = true,
        },
        (m, t) => CreateFixedFunctionMaterial_(m, t, true, true, true),
        $$"""
          {{GlslConstants.FRAGMENT_HEADER_WITH_TEXTURES}}

          {{GlslUtil.LIGHT_HEADER}}
          uniform bool hasSpecular;
          uniform float shininess;
          uniform sampler2D texture0;

          in vec3 vertexPosition;
          in vec3 vertexNormal;
          in vec4 vertexColor0;
          in vec2 uv0;

          out vec4 fragColor;

          {{GlslUtil.GetGetIndividualLightColorsFunction()}}

          {{GlslUtil.GetGetMergedLightColorsFunction()}}

          void main() {
            // Have to renormalize because the vertex normals can become distorted when interpolated.
            vec3 fragNormal = normalize(vertexNormal);
          
            vec4 mergedLightDiffuseColor = vec4(0);
            vec4 mergedLightSpecularColor = vec4(0);
            getMergedLightColors(vertexPosition, fragNormal, shininess, mergedLightDiffuseColor, mergedLightSpecularColor);
          
            vec3 colorComponent = vertexColor0.rgb*texture(texture0, uv0).rgb*mergedLightDiffuseColor.rgb;
          
            float alphaComponent = vertexColor0.a*texture(texture0, uv0).a;
          
            fragColor = vec4(colorComponent, alphaComponent);
          }
          """);

  [Test]
  public void TestWithSphericalReflectionMapping()
    => AssertGlsl_(
        new MockMaterialOptions { WithNormals = true, },
        (m, t) => {
          t.UvType = UvType.SPHERICAL;
          CreateFixedFunctionMaterial_(m, t, false, true, false);
        },
        $$"""
          {{GlslConstants.FRAGMENT_HEADER_WITH_TEXTURES}}

          uniform mat4 {{GlslConstants.UNIFORM_VIEW_MATRIX_NAME}};

          uniform sampler2D texture0;

          in vec3 vertexPosition;
          in vec3 vertexNormal;

          out vec4 fragColor;

          void main() {
            // Have to renormalize because the vertex normals can become distorted when interpolated.
            vec3 fragNormal = normalize(vertexNormal);
          
            vec2 sphericalReflectionUv = normalize(mat3(viewMatrix) * fragNormal).xy * vec2(0.5, -0.5) + 0.5;
          
            vec3 colorComponent = texture(texture0, sphericalReflectionUv).rgb;
          
            float alphaComponent = texture(texture0, sphericalReflectionUv).a;
          
            fragColor = vec4(colorComponent, alphaComponent);
          }
          """);

  private static void AssertGlsl_(
      MockMaterialOptions options,
      Action<IFixedFunctionMaterial, ITexture> createMaterial,
      string expectedSource)
    => Assert.AreEqual(
        expectedSource,
        MockMaterial.BuildAndGetSource(
                        options with {
                            TransparencyType = TransparencyType.TRANSPARENT
                        },
                        mm => {
                          var texture = mm.CreateTexture(
                              FinImage.Create1x1FromColor(Color.White));
                          var material = mm.AddFixedFunctionMaterial();
                          createMaterial(material, texture);
                          return material;
                        })
                    .FragmentShaderSource);

  private static void CreateFixedFunctionMaterial_(
      IFixedFunctionMaterial material,
      IReadOnlyTexture texture,
      bool withLighting,
      bool withTexture,
      bool withVertexColor) {
    material.SetTextureSource(0, texture);

    var equations = material.Equations;

    var colorOps = equations.ColorOps;
    var scalarOps = equations.ScalarOps;

    IColorValue? outputColor = colorOps.One;
    IScalarValue? outputAlpha = scalarOps.One;

    if (withVertexColor) {
      outputColor = colorOps.Multiply(
          outputColor,
          equations.CreateOrGetColorInput(FixedFunctionSource.VERTEX_COLOR_0));
      outputAlpha = scalarOps.Multiply(
          outputAlpha,
          equations.CreateOrGetScalarInput(FixedFunctionSource.VERTEX_ALPHA_0));
    }

    if (withTexture) {
      outputColor = colorOps.Multiply(
          outputColor,
          equations.CreateOrGetColorInput(FixedFunctionSource.TEXTURE_COLOR_0));
      outputAlpha = scalarOps.Multiply(
          outputAlpha,
          equations.CreateOrGetScalarInput(
              FixedFunctionSource.TEXTURE_ALPHA_0));
    }

    if (withLighting) {
      outputColor = colorOps.Multiply(outputColor,
                                      equations.GetMergedLightDiffuseColor());
    }

    equations.CreateColorOutput(FixedFunctionSource.OUTPUT_COLOR,
                                outputColor ?? colorOps.Zero);
    equations.CreateScalarOutput(FixedFunctionSource.OUTPUT_ALPHA,
                                 outputAlpha ?? scalarOps.Zero);
  }
}