using System;
using System.Collections.Generic;
using System.Linq;

using fin.image.util;
using fin.model;
using fin.model.util;
using fin.shaders.glsl;
using fin.util.asserts;
using fin.util.enumerables;
using fin.util.strings;

namespace fin.language.equations.fixedFunction;

public sealed class FixedFunctionEquationsGlslPrinter(
    IReadOnlyModel model,
    bool isSelectable) {
  private readonly IReadOnlyList<IReadOnlyModelAnimation> animations_
      = model.AnimationManager.Animations;

  public string Print(IReadOnlyFixedFunctionMaterial material,
                      IShaderRequirements shaderRequirements) {
    var sb = new IndentedStringBuilder();
    this.Print(sb, material, shaderRequirements);
    return sb.ToString();
  }

  public void Print(
      IndentedStringBuilder sb,
      IReadOnlyFixedFunctionMaterial material,
      IShaderRequirements shaderRequirements) {
    var equations = material.Equations;
    var registers = material.Registers;
    var textures = material.TextureSources;

    var normalTexture = material.NormalTexture;
    var hasNormalTexture = normalTexture != null;

    var usesAnyTextures = textures.Concat(normalTexture).Nonnull().Any();
    sb.AppendLine(usesAnyTextures
                      ? GlslConstants.FRAGMENT_HEADER_WITH_TEXTURES
                      : GlslConstants.FRAGMENT_HEADER_WITHOUT_TEXTURES);
    sb.AppendLine();

    var usesSphericalReflectionMapping
        = shaderRequirements.UsesSphericalReflectionMapping;
    var usesLinearReflectionMapping
        = shaderRequirements.UsesLinearReflectionMapping;
    if (usesSphericalReflectionMapping || usesLinearReflectionMapping) {
      sb.AppendLine($"uniform mat4 {GlslConstants.UNIFORM_VIEW_MATRIX_NAME};");
      sb.AppendLine();
    }

    var hasIndividualLights =
        Enumerable
            .Range(0, MaterialConstants.MAX_LIGHTS)
            .Select(i => equations.DoOutputsDependOn(
            [
                FixedFunctionSource.LIGHT_DIFFUSE_COLOR_0 + i,
                FixedFunctionSource.LIGHT_DIFFUSE_ALPHA_0 + i,
                FixedFunctionSource.LIGHT_SPECULAR_COLOR_0 + i,
                FixedFunctionSource.LIGHT_SPECULAR_ALPHA_0 + i
            ]))
            .ToArray();
    var dependsOnAnIndividualLight =
        !material.IgnoreLights &&
        hasIndividualLights.Any(value => value);
    var dependsOnMergedLights =
        !material.IgnoreLights &&
        equations.DoOutputsDependOn(
        [
            FixedFunctionSource.LIGHT_DIFFUSE_COLOR_MERGED,
            FixedFunctionSource.LIGHT_DIFFUSE_ALPHA_MERGED,
            FixedFunctionSource.LIGHT_SPECULAR_COLOR_MERGED,
            FixedFunctionSource.LIGHT_SPECULAR_ALPHA_MERGED
        ]);

    var dependsOnCosNormalView =
        equations.DoOutputsDependOn(FixedFunctionSource.COS_NORMAL_VIEW);

    var dependsOnLights = dependsOnMergedLights || dependsOnAnIndividualLight;
    var dependsOnNormals = dependsOnLights ||
                           usesSphericalReflectionMapping ||
                           usesLinearReflectionMapping ||
                           dependsOnCosNormalView;

    var dependsOnAmbientLight = equations.DoOutputsDependOn(
    [
        FixedFunctionSource.LIGHT_AMBIENT_COLOR,
        FixedFunctionSource.LIGHT_AMBIENT_ALPHA
    ]);

    // TODO: Optimize this if we only need ambient
    if (dependsOnLights || dependsOnAmbientLight) {
      sb.AppendLine(GlslUtil.LIGHT_HEADER);
      sb.AppendLine($"uniform bool {GlslConstants.UNIFORM_HAS_SPECULAR_NAME};");
      sb.AppendLine($"uniform float {GlslConstants.UNIFORM_SHININESS_NAME};");
    }

    else if (dependsOnCosNormalView) {
      sb.AppendLine($"uniform vec3 {GlslConstants.UNIFORM_CAMERA_POSITION_NAME};");
    }

    GlslUtil.MaybeAppendPrimitiveMetadataHeader(sb, isSelectable);

    var dependsOnIndividualTextures =
        Enumerable
            .Range(0, MaterialConstants.MAX_TEXTURES)
            .Select(equations.DoOutputsDependOnTextureSource)
            .ToArray();

    sb.AppendTextureHeadersIfNeeded(
        dependsOnIndividualTextures
            .Select((dependsOnTexture, i) => (i, dependsOnTexture))
            .Where(tuple => tuple.dependsOnTexture)
            .Select(tuple => textures[tuple.i])
            .ConcatIfNonnull(material.NormalTexture),
        this.animations_);

    var hadUniform = false;
    for (var t = 0; t < MaterialConstants.MAX_TEXTURES; ++t) {
      if (dependsOnIndividualTextures[t]) {
        hadUniform = true;
        sb.AppendLine(
            $"uniform {GlslUtil.GetTypeOfTexture(textures[t], this.animations_)} texture{t};");
      }
    }

    if (hasNormalTexture) {
      sb.AppendLine(
          $"uniform {GlslUtil.GetTypeOfTexture(normalTexture, this.animations_)} normalTexture;");
      hadUniform = true;
    }

    var dependsOnBlendColor = equations.DoOutputsDependOn(
    [
        FixedFunctionSource.BLEND_COLOR,
        FixedFunctionSource.BLEND_ALPHA
    ]);
    if (dependsOnBlendColor) {
      sb.AppendLine($"uniform vec4 blendColor;");
    }

    foreach (var colorRegister in registers.ColorRegisters) {
      if (equations.DoOutputsDependOn(colorRegister)) {
        hadUniform = true;
        sb.AppendLine($"uniform vec3 color_{colorRegister.Name};");
      }
    }

    foreach (var scalarRegister in registers.ScalarRegisters) {
      if (equations.DoOutputsDependOn(scalarRegister)) {
        hadUniform = true;
        sb.AppendLine($"uniform float scalar_{scalarRegister.Name};");
      }
    }

    var hasWrittenLineBetweenUniformsAndIns = false;
    var hasWrittenAnyIns = false;

    void AppendLineBetweenUniformsAndIns() {
      hasWrittenAnyIns = true;
      if (hadUniform && !hasWrittenLineBetweenUniformsAndIns) {
        hasWrittenLineBetweenUniformsAndIns = true;
        sb.AppendLine();
      }
    }

    if (dependsOnNormals) {
      AppendLineBetweenUniformsAndIns();
      sb.AppendLine("in vec3 vertexPosition;");
      sb.AppendLine("in vec3 vertexNormal;");

      if (hasNormalTexture &&
          shaderRequirements.TangentType == TangentType.DEFINED) {
        sb.AppendLine("""
                      in vec3 tangent;
                      in vec3 binormal;
                      """);
      }
    }

    var usedColors = shaderRequirements.UsedColors;
    for (var i = 0; i < usedColors.Length; ++i) {
      if (usedColors[i]) {
        AppendLineBetweenUniformsAndIns();
        sb.AppendLine($"in vec4 {GlslConstants.IN_VERTEX_COLOR_NAME}{i};");
      }
    }

    var usedUvs = shaderRequirements.UsedUvs;
    for (var i = 0; i < usedUvs.Length; ++i) {
      if (usedUvs[i]) {
        AppendLineBetweenUniformsAndIns();
        sb.AppendLine($"in vec2 {GlslConstants.IN_UV_NAME}{i};");
      }
    }

    if (hasWrittenAnyIns) {
      sb.AppendLine();
    }

    sb.AppendLine("out vec4 fragColor;");

    if (dependsOnLights) {
      sb.AppendLine(
          $"""

           {GlslUtil.GetGetIndividualLightColorsFunction()}
           """);

      if (dependsOnMergedLights) {
        sb.AppendLine($"""

                       {GlslUtil.GetGetMergedLightColorsFunction()}
                       """);
      }
    }

    sb.AppendLine();
    sb.AppendBlock(
        "void main()",
        () => {
          // Calculate lighting
          if (dependsOnNormals) {
            if (!hasNormalTexture) {
              sb.AppendLine(
                  """
                  // Have to renormalize because the vertex normals can become distorted when interpolated.
                  vec3 fragNormal = normalize(vertexNormal);

                  """);
            } else {
              sb.AppendLine(
                  """
                  // Have to renormalize because the vertex normals can become distorted when interpolated.
                  vec3 fragNormal = normalize(vertexNormal);

                  """);

              if (shaderRequirements.TangentType is TangentType.CALCULATED) {
                // Shamelessly stolen from:
                // https://community.khronos.org/t/computing-the-tangent-space-in-the-fragment-shader/52861
                var texCoordName
                    = $"{GlslConstants.IN_UV_NAME}{normalTexture.UvIndex}";
                sb.Append(
                    """
                    vec3 dp1 = dFdx(vertexPosition);
                    vec3 dp2 = dFdy(vertexPosition);
                    vec2 normalTexCoord =
                    """);
                GlslUtil.AppendGetTextureUv(
                    sb,
                    "normalTexture",
                    texCoordName,
                    normalTexture,
                    this.animations_);
                sb.AppendLine(
                    """
                    ;
                    vec2 duv1 = dFdx(normalTexCoord);
                    vec2 duv2 = dFdy(normalTexCoord);
                    
                    vec3 dp2perp = cross(dp2, fragNormal);
                    vec3 dp1perp = cross(fragNormal, dp1);
                    vec3 T = dp2perp * duv1.x + dp1perp * duv2.x;
                    vec3 B = dp2perp * duv1.y + dp1perp * duv2.y;
                    
                    // Construct scale-invariant frame (avoids NaN on degenerate UVs)
                    float invmax = inversesqrt(max(dot(T, T), dot(B, B)));
                    mat3 TBN = mat3(T * invmax, B * invmax, fragNormal);

                    """);
              }

              sb.AppendLine(
                  $"""
                   vec3 textureNormal = {GlslUtil.ReadColorFromTexture("normalTexture", $"{GlslConstants.IN_UV_NAME}{normalTexture?.UvIndex ?? 0}", normalTexture, this.animations_)}.xyz * 2.0 - 1.0;
                   fragNormal = normalize(TBN * textureNormal);

                   """);
            }

            if (dependsOnCosNormalView) {
              sb.AppendLine(
                  $"""
                   float cosNormalView = max(0.0, dot(fragNormal, normalize({GlslConstants.UNIFORM_CAMERA_POSITION_NAME} - vertexPosition)));

                   """);
            }

            if (usesSphericalReflectionMapping) {
              sb.AppendLine($"""
                             vec2 {GlslConstants.IN_SPHERICAL_REFLECTION_UV_NAME} = normalize(mat3({GlslConstants.UNIFORM_VIEW_MATRIX_NAME}) * fragNormal).xy * vec2(0.5, -0.5) + 0.5;

                             """);
            }

            if (usesLinearReflectionMapping) {
              sb.AppendLine($"""
                             vec2 {GlslConstants.IN_LINEAR_REFLECTION_UV_NAME} = acos(normalize(mat3({GlslConstants.UNIFORM_VIEW_MATRIX_NAME}) * fragNormal).xy) / 3.14159;

                             """);
            }

            // TODO: Optimize this if the shader depends on merged lighting as well as individual lights for some reason.
            if (dependsOnAnIndividualLight) {
              sb.AppendLine(
                  $$"""
                    vec4 individualLightDiffuseColors[{{MaterialConstants.MAX_LIGHTS}}];
                    vec4 individualLightSpecularColors[{{MaterialConstants.MAX_LIGHTS}}];

                    for (int i = 0; i < {{MaterialConstants.MAX_LIGHTS}}; ++i) {
                      vec4 diffuseLightColor = vec4(0);
                      vec4 specularLightColor = vec4(0);
                      
                      getIndividualLightColors(lights[i], vertexPosition, fragNormal, {{GlslConstants.UNIFORM_SHININESS_NAME}}, diffuseLightColor, specularLightColor);
                      
                      individualLightDiffuseColors[i] = diffuseLightColor;
                      individualLightSpecularColors[i] = specularLightColor;
                    }

                    """);
            }

            if (dependsOnMergedLights) {
              sb.AppendLine(
                  $"""
                   vec4 mergedLightDiffuseColor = vec4(0);
                   vec4 mergedLightSpecularColor = vec4(0);
                   getMergedLightColors(vertexPosition, fragNormal, {GlslConstants.UNIFORM_SHININESS_NAME}, mergedLightDiffuseColor, mergedLightSpecularColor);

                   """);
            }
          }

          // TODO: Get tree of all values that this depends on, in case there needs to be other variables defined before.
          var outputColor =
              equations.ColorOutputs[FixedFunctionSource.OUTPUT_COLOR];

          sb.Append("vec3 colorComponent = ");
          this.PrintColorValue_(sb, outputColor.ColorValue, textures);
          sb.AppendLine(";");
          sb.AppendLine();

          var outputAlpha =
              equations.ScalarOutputs[FixedFunctionSource.OUTPUT_ALPHA];

          sb.Append("float alphaComponent = ");
          this.PrintScalarValue_(sb, outputAlpha.ScalarValue, textures);
          sb.AppendLine(";");
          sb.AppendLine();

          if (material.GetTransparencyType() == TransparencyType.TRANSPARENT) {
            sb.AppendLine(
                $"{GlslConstants.UNIFORM_FRAG_COLOR_NAME} = vec4(colorComponent, alphaComponent);");
          } else {
            sb.AppendLine(
                $"{GlslConstants.UNIFORM_FRAG_COLOR_NAME} = vec4(colorComponent, 1);");
          }

          GlslUtil.MaybeAppendSelectedColorMutation(
              sb,
              isSelectable);

          var alphaOpValue =
              DetermineAlphaOpValue_(
                  material.AlphaOp,
                  DetermineAlphaCompareType_(
                      material.AlphaCompareType0,
                      material.AlphaReference0),
                  DetermineAlphaCompareType_(
                      material.AlphaCompareType1,
                      material.AlphaReference1));

          if (alphaOpValue != AlphaOpValue.ALWAYS_TRUE) {
            sb.AppendLine();

            var alphaCompareText0 =
                GetAlphaCompareText_(material.AlphaCompareType0,
                                     "alphaComponent",
                                     material.AlphaReference0);
            var alphaCompareText1 =
                GetAlphaCompareText_(material.AlphaCompareType1,
                                     "alphaComponent",
                                     material.AlphaReference1);

            switch (alphaOpValue) {
              case AlphaOpValue.ONLY_0_REQUIRED: {
                sb.AppendLine($$"""
                                if (!({{alphaCompareText0}})) {
                                  discard;
                                }
                                """);
                break;
              }
              case AlphaOpValue.ONLY_1_REQUIRED: {
                sb.AppendLine($$"""
                                if (!({{alphaCompareText1}})) {
                                  discard;
                                }
                                """);
                break;
              }
              case AlphaOpValue.BOTH_REQUIRED: {
                switch (material.AlphaOp) {
                  case AlphaOp.And: {
                    sb.Append(
                        $"if (!({alphaCompareText0} && {alphaCompareText1})");
                    break;
                  }
                  case AlphaOp.Or: {
                    sb.Append(
                        $"if (!({alphaCompareText0} || {alphaCompareText1})");
                    break;
                  }
                  case AlphaOp.XOR: {
                    sb.AppendLine($"bool a = {alphaCompareText0};");
                    sb.AppendLine($"bool b = {alphaCompareText1};");
                    sb.Append(
                        "if (!(any(bvec2(all(bvec2(!a, b)), all(bvec2(a, !b)))))");
                    break;
                  }
                  case AlphaOp.XNOR: {
                    sb.AppendLine($"bool a = {alphaCompareText0};");
                    sb.AppendLine($"bool b = {alphaCompareText1};");
                    sb.Append(
                        "if (!(any(bvec2(all(bvec2(!a, !b)), all(bvec2(a, b)))))");
                    break;
                  }
                  default: throw new ArgumentOutOfRangeException();
                }

                sb.AppendLine("""
                              ) {
                                discard;
                              }
                              """);
                break;
              }
              case AlphaOpValue.ALWAYS_FALSE: {
                sb.AppendLine("discard;");
                break;
              }
              default: throw new ArgumentOutOfRangeException();
            }
          }
        });
  }

  private static string GetAlphaCompareText_(
      AlphaCompareType alphaCompareType,
      string alphaAccessorText,
      float reference)
    => alphaCompareType switch {
        AlphaCompareType.Never => "false",
        AlphaCompareType.Less =>
            $"{alphaAccessorText} < {reference:0.0###########}",
        AlphaCompareType.Equal =>
            $"{alphaAccessorText} == {reference:0.0###########}",
        AlphaCompareType.LEqual =>
            $"{alphaAccessorText} <= {reference:0.0###########}",
        AlphaCompareType.Greater =>
            $"{alphaAccessorText} > {reference:0.0###########}",
        AlphaCompareType.NEqual =>
            $"{alphaAccessorText} != {reference:0.0###########}",
        AlphaCompareType.GEqual =>
            $"{alphaAccessorText} >= {reference:0.0###########}",
        AlphaCompareType.Always => "true",
        _ => throw new ArgumentOutOfRangeException(
            nameof(alphaCompareType),
            alphaCompareType,
            null)
    };

  private enum AlphaOpValue {
    ONLY_0_REQUIRED,
    ONLY_1_REQUIRED,
    BOTH_REQUIRED,
    ALWAYS_TRUE,
    ALWAYS_FALSE,
  }

  private static AlphaOpValue DetermineAlphaOpValue_(
      AlphaOp alphaOp,
      AlphaCompareValue compareValue0,
      AlphaCompareValue compareValue1) {
    var is0False = compareValue0 == AlphaCompareValue.ALWAYS_FALSE;
    var is0True = compareValue0 == AlphaCompareValue.ALWAYS_TRUE;
    var is1False = compareValue1 == AlphaCompareValue.ALWAYS_FALSE;
    var is1True = compareValue1 == AlphaCompareValue.ALWAYS_TRUE;

    if (alphaOp == AlphaOp.And) {
      if (is0False || is1False) {
        return AlphaOpValue.ALWAYS_FALSE;
      }

      if (is0True && is1True) {
        return AlphaOpValue.ALWAYS_TRUE;
      }

      if (is0True) {
        return AlphaOpValue.ONLY_1_REQUIRED;
      }

      if (is1True) {
        return AlphaOpValue.ONLY_0_REQUIRED;
      }

      return AlphaOpValue.BOTH_REQUIRED;
    }

    if (alphaOp == AlphaOp.Or) {
      if (is0True || is1True) {
        return AlphaOpValue.ALWAYS_TRUE;
      }

      if (is0False && is1False) {
        return AlphaOpValue.ALWAYS_FALSE;
      }

      if (is0False) {
        return AlphaOpValue.ONLY_1_REQUIRED;
      }

      if (is1False) {
        return AlphaOpValue.ONLY_0_REQUIRED;
      }

      return AlphaOpValue.BOTH_REQUIRED;
    }

    return AlphaOpValue.BOTH_REQUIRED;
  }

  private enum AlphaCompareValue {
    INDETERMINATE,
    ALWAYS_TRUE,
    ALWAYS_FALSE,
  }

  private static AlphaCompareValue DetermineAlphaCompareType_(
      AlphaCompareType compareType,
      float reference) {
    var isReference0 = Math.Abs(reference - 0) < .001;
    var isReference1 = Math.Abs(reference - 1) < .001;

    if (compareType == AlphaCompareType.Always ||
        (compareType == AlphaCompareType.GEqual && isReference0) ||
        (compareType == AlphaCompareType.LEqual && isReference1)) {
      return AlphaCompareValue.ALWAYS_TRUE;
    }

    if (compareType == AlphaCompareType.Never ||
        (compareType == AlphaCompareType.Greater && isReference1) ||
        (compareType == AlphaCompareType.Less && isReference0)) {
      return AlphaCompareValue.ALWAYS_FALSE;
    }

    return AlphaCompareValue.INDETERMINATE;
  }

  private void PrintScalarValue_(
      IndentedStringBuilder sb,
      IScalarValue value,
      IReadOnlyList<IReadOnlyTexture> textures,
      bool wrapExpressions = false) {
    if (value is IScalarExpression expression) {
      if (wrapExpressions) {
        sb.Append("(");
      }

      this.PrintScalarExpression_(sb, expression, textures);
      if (wrapExpressions) {
        sb.Append(")");
      }
    } else if (value is IScalarTerm term) {
      this.PrintScalarTerm_(sb, term, textures);
    } else if (value is IScalarFactor factor) {
      this.PrintScalarFactor_(sb, factor, textures);
    } else {
      Asserts.Fail("Unsupported value type!");
    }
  }

  private void PrintScalarExpression_(
      IndentedStringBuilder sb,
      IScalarExpression expression,
      IReadOnlyList<IReadOnlyTexture> textures) {
    var terms = expression.Terms;

    for (var i = 0; i < terms.Count; ++i) {
      var term = terms[i];

      if (i > 0) {
        sb.Append(" + ");
      }

      this.PrintScalarValue_(sb, term, textures);
    }
  }

  private void PrintScalarTerm_(
      IndentedStringBuilder sb,
      IScalarTerm scalarTerm,
      IReadOnlyList<IReadOnlyTexture> textures) {
    var numerators = scalarTerm.NumeratorFactors;
    var denominators = scalarTerm.DenominatorFactors;

    if (numerators.Count > 0) {
      for (var i = 0; i < numerators.Count; ++i) {
        var numerator = numerators[i];

        if (i > 0) {
          sb.Append("*");
        }

        this.PrintScalarValue_(sb, numerator, textures, true);
      }
    } else {
      PrintFloat_(sb, 1);
    }

    if (denominators != null) {
      for (var i = 0; i < denominators.Count; ++i) {
        var denominator = denominators[i];

        sb.Append("/");

        this.PrintScalarValue_(sb, denominator, textures, true);
      }
    }
  }

  private void PrintScalarFactor_(
      IndentedStringBuilder sb,
      IScalarFactor factor,
      IReadOnlyList<IReadOnlyTexture> textures) {
    if (factor is IScalarIdentifiedValue<FixedFunctionSource>
        identifiedValue) {
      this.PrintScalarIdentifiedValue_(sb, identifiedValue, textures);
    } else if (factor is IScalarNamedValue namedValue) {
      PrintScalarNamedValue_(sb, namedValue);
    } else if (factor is IScalarConstant constant) {
      PrintScalarConstant_(sb, constant);
    } else if
        (factor is IColorNamedValueSwizzle<FixedFunctionSource>
         namedSwizzle) {
      this.PrintColorNamedValueSwizzle_(sb, namedSwizzle, textures);
    } else if (factor is IColorValueSwizzle swizzle) {
      this.PrintColorValueSwizzle_(sb, swizzle, textures);
    } else {
      Asserts.Fail("Unsupported factor type!");
    }
  }

  private static void PrintScalarNamedValue_(
      IndentedStringBuilder sb,
      IScalarNamedValue namedValue)
    => sb.Append($"scalar_{namedValue.Name}");

  private void PrintScalarIdentifiedValue_(
      IndentedStringBuilder sb,
      IScalarIdentifiedValue<FixedFunctionSource> identifiedValue,
      IReadOnlyList<IReadOnlyTexture> textures)
    => sb.Append(this.GetScalarIdentifiedValue_(identifiedValue, textures));

  private string GetScalarIdentifiedValue_(
      IScalarIdentifiedValue<FixedFunctionSource> identifiedValue,
      IReadOnlyList<IReadOnlyTexture> textures) {
    var id = identifiedValue.Identifier;
    var isTextureAlpha = id is >= FixedFunctionSource.TEXTURE_ALPHA_0
                               and <= FixedFunctionSource.TEXTURE_ALPHA_7;

    if (isTextureAlpha) {
      var textureIndex =
          (int) id - (int) FixedFunctionSource.TEXTURE_ALPHA_0;

      var sb = new IndentedStringBuilder();
      this.AppendTextureValue_(sb, textureIndex, textures);
      sb.Append(".a");

      return sb.ToString();
    }

    if (IsInRange_(id,
                   FixedFunctionSource.LIGHT_DIFFUSE_ALPHA_0,
                   FixedFunctionSource.LIGHT_DIFFUSE_ALPHA_7,
                   out var globalDiffuseAlphaIndex)) {
      return $"individualLightDiffuseColors[{globalDiffuseAlphaIndex}].a";
    }

    if (IsInRange_(id,
                   FixedFunctionSource.LIGHT_SPECULAR_ALPHA_0,
                   FixedFunctionSource.LIGHT_SPECULAR_ALPHA_7,
                   out var globalSpecularAlphaIndex)) {
      return $"individualLightSpecularColors[{globalSpecularAlphaIndex}].a";
    }

    return identifiedValue.Identifier switch {
        FixedFunctionSource.LIGHT_DIFFUSE_ALPHA_MERGED =>
            "mergedLightDiffuseColor.a",
        FixedFunctionSource.LIGHT_SPECULAR_ALPHA_MERGED =>
            "mergedLightSpecularColor.a",

        FixedFunctionSource.LIGHT_AMBIENT_ALPHA => "ambientLightColor.a",

        FixedFunctionSource.BLEND_ALPHA => "blendColor.a",

        FixedFunctionSource.VERTEX_ALPHA_0 =>
            $"{GlslConstants.IN_VERTEX_COLOR_NAME}0.a",
        FixedFunctionSource.VERTEX_ALPHA_1 =>
            $"{GlslConstants.IN_VERTEX_COLOR_NAME}1.a",

        FixedFunctionSource.COS_NORMAL_VIEW => "cosNormalView",

        FixedFunctionSource.UNDEFINED => "1",
        _                             => throw new ArgumentOutOfRangeException()
    };
  }

  private static void PrintScalarConstant_(IndentedStringBuilder sb,
                                           IScalarConstant constant)
    => PrintFloat_(sb, constant.Value);

  private static void PrintFloat_(IndentedStringBuilder sb, float value)
    => sb.Append($"{value:0.0######}");

  private enum WrapType {
    NEVER,
    EXPRESSIONS,
    ALWAYS
  }

  private void PrintColorValue_(
      IndentedStringBuilder sb,
      IColorValue value,
      IReadOnlyList<IReadOnlyTexture> textures,
      WrapType wrapType = WrapType.NEVER) {
    var clamp = value.Clamp;

    if (clamp) {
      sb.Append("clamp(");
    }

    if (value is IColorExpression expression) {
      var wrapExpressions =
          wrapType is WrapType.EXPRESSIONS or WrapType.ALWAYS;
      if (wrapExpressions) {
        sb.Append("(");
      }

      this.PrintColorExpression_(sb, expression, textures);
      if (wrapExpressions) {
        sb.Append(")");
      }
    } else if (value is IColorTerm term) {
      var wrapTerms = wrapType == WrapType.ALWAYS;
      if (wrapTerms) {
        sb.Append("(");
      }

      this.PrintColorTerm_(sb, term, textures);
      if (wrapTerms) {
        sb.Append(")");
      }
    } else if (value is IColorFactor factor) {
      var wrapFactors = wrapType == WrapType.ALWAYS;
      if (wrapFactors) {
        sb.Append("(");
      }

      this.PrintColorFactor_(sb, factor, textures);
      if (wrapFactors) {
        sb.Append(")");
      }
    } else if (value is IColorValueTernaryOperator ternaryOperator) {
      this.PrintColorTernaryOperator_(sb, ternaryOperator, textures);
    } else {
      Asserts.Fail("Unsupported value type!");
    }

    if (clamp) {
      sb.Append(", 0.0, 1.0)");
    }
  }

  private void PrintColorExpression_(
      IndentedStringBuilder sb,
      IColorExpression expression,
      IReadOnlyList<IReadOnlyTexture> textures) {
    var terms = expression.Terms;

    for (var i = 0; i < terms.Count; ++i) {
      var term = terms[i];

      if (i > 0) {
        sb.Append(" + ");
      }

      this.PrintColorValue_(sb, term, textures);
    }
  }

  private void PrintColorTerm_(
      IndentedStringBuilder sb,
      IColorTerm scalarTerm,
      IReadOnlyList<IReadOnlyTexture> textures) {
    var numerators = scalarTerm.NumeratorFactors;
    var denominators = scalarTerm.DenominatorFactors;

    if (numerators.Count > 0) {
      for (var i = 0; i < numerators.Count; ++i) {
        var numerator = numerators[i];

        if (i > 0) {
          sb.Append("*");
        }

        this.PrintColorValue_(sb, numerator, textures, WrapType.EXPRESSIONS);
      }
    } else {
      PrintFloat_(sb, 1);
    }

    if (denominators != null) {
      for (var i = 0; i < denominators.Count; ++i) {
        var denominator = denominators[i];

        sb.Append("/");

        this.PrintColorValue_(sb,
                              denominator,
                              textures,
                              WrapType.EXPRESSIONS);
      }
    }
  }

  private void PrintColorFactor_(
      IndentedStringBuilder sb,
      IColorFactor factor,
      IReadOnlyList<IReadOnlyTexture> textures) {
    if (factor is IColorIdentifiedValue<FixedFunctionSource>
        identifiedValue) {
      this.PrintColorIdentifiedValue_(sb, identifiedValue, textures);
    } else if (factor is IColorNamedValue namedValue) {
      PrintColorNamedValue_(sb, namedValue);
    } else {
      var useIntensity = factor.Intensity != null;

      if (!useIntensity) {
        var r = factor.R;
        var g = factor.G;
        var b = factor.B;

        sb.Append("vec3(");
        this.PrintScalarValue_(sb, r, textures);
        sb.Append(",");
        this.PrintScalarValue_(sb, g, textures);
        sb.Append(",");
        this.PrintScalarValue_(sb, b, textures);
        sb.Append(")");
      } else {
        sb.Append("vec3(");
        this.PrintScalarValue_(sb, factor.Intensity!, textures);
        sb.Append(")");
      }
    }
  }

  private void PrintColorIdentifiedValue_(
      IndentedStringBuilder sb,
      IColorIdentifiedValue<FixedFunctionSource> identifiedValue,
      IReadOnlyList<IReadOnlyTexture> textures)
    => this.GetColorNamedValue_(sb, identifiedValue, textures);

  private static void PrintColorNamedValue_(
      IndentedStringBuilder sb,
      IColorNamedValue namedValue)
    => sb.Append($"color_{namedValue.Name}");

  private void GetColorNamedValue_(
      IndentedStringBuilder sb,
      IColorIdentifiedValue<FixedFunctionSource> identifiedValue,
      IReadOnlyList<IReadOnlyTexture> textures) {
    var id = identifiedValue.Identifier;
    var isTextureColor = id is >= FixedFunctionSource.TEXTURE_COLOR_0
                               and <= FixedFunctionSource.TEXTURE_COLOR_7;
    var isTextureAlpha = id is >= FixedFunctionSource.TEXTURE_ALPHA_0
                               and <= FixedFunctionSource.TEXTURE_ALPHA_7;

    if (isTextureColor || isTextureAlpha) {
      var textureIndex =
          isTextureColor
              ? (int) id - (int) FixedFunctionSource.TEXTURE_COLOR_0
              : (int) id - (int) FixedFunctionSource.TEXTURE_ALPHA_0;

      if (isTextureColor) {
        this.AppendTextureValue_(sb, textureIndex, textures);
        sb.Append(".rgb");
      } else {
        sb.Append("vec3(");
        this.AppendTextureValue_(sb, textureIndex, textures);
        sb.Append(".a)");
      }

      return;
    }

    if (IsInRange_(id,
                   FixedFunctionSource.LIGHT_DIFFUSE_COLOR_0,
                   FixedFunctionSource.LIGHT_DIFFUSE_COLOR_7,
                   out var globalDiffuseColorIndex)) {
      sb.Append($"individualLightDiffuseColors[{globalDiffuseColorIndex}].rgb");
      return;
    }

    if (IsInRange_(id,
                   FixedFunctionSource.LIGHT_DIFFUSE_ALPHA_0,
                   FixedFunctionSource.LIGHT_DIFFUSE_ALPHA_7,
                   out var globalDiffuseAlphaIndex)) {
      sb.Append($"individualLightDiffuseColors[{globalDiffuseAlphaIndex}].aaa");
      return;
    }

    if (IsInRange_(id,
                   FixedFunctionSource.LIGHT_SPECULAR_COLOR_0,
                   FixedFunctionSource.LIGHT_SPECULAR_COLOR_7,
                   out var globalSpecularColorIndex)) {
      sb.Append(
          $"individualLightSpecularColors[{globalSpecularColorIndex}].rgb");
      return;
    }

    if (IsInRange_(id,
                   FixedFunctionSource.LIGHT_SPECULAR_ALPHA_0,
                   FixedFunctionSource.LIGHT_SPECULAR_ALPHA_7,
                   out var globalSpecularAlphaIndex)) {
      sb.Append(
          $"individualLightSpecularColors[{globalSpecularAlphaIndex}].aaa");
      return;
    }

    switch (identifiedValue.Identifier) {
      case FixedFunctionSource.LIGHT_DIFFUSE_COLOR_MERGED:
        sb.Append("mergedLightDiffuseColor.rgb");
        break;
      case FixedFunctionSource.LIGHT_DIFFUSE_ALPHA_MERGED:
        sb.Append("mergedLightDiffuseColor.aaa");
        break;
      case FixedFunctionSource.LIGHT_SPECULAR_COLOR_MERGED:
        sb.Append("mergedLightSpecularColor.rgb");
        break;
      case FixedFunctionSource.LIGHT_SPECULAR_ALPHA_MERGED:
        sb.Append("mergedLightSpecularColor.aaa");
        break;
      case FixedFunctionSource.LIGHT_AMBIENT_COLOR:
        sb.Append("ambientLightColor.rgb");
        break;
      case FixedFunctionSource.LIGHT_AMBIENT_ALPHA:
        sb.Append("ambientLightColor.aaa");
        break;
      case FixedFunctionSource.BLEND_COLOR:
        sb.Append("blendColor.rgb");
        break;
      case FixedFunctionSource.BLEND_ALPHA:
        sb.Append("blendColor.aaa");
        break;
      case FixedFunctionSource.VERTEX_COLOR_0:
        sb.Append(GlslConstants.IN_VERTEX_COLOR_NAME).Append("0.rgb");
        break;
      case FixedFunctionSource.VERTEX_COLOR_1:
        sb.Append(GlslConstants.IN_VERTEX_COLOR_NAME).Append("1.rgb");
        break;
      case FixedFunctionSource.VERTEX_ALPHA_0:
        sb.Append(GlslConstants.IN_VERTEX_COLOR_NAME).Append("0.aaa");
        break;
      case FixedFunctionSource.VERTEX_ALPHA_1:
        sb.Append(GlslConstants.IN_VERTEX_COLOR_NAME).Append("1.aaa");
        break;
      case FixedFunctionSource.COS_NORMAL_VIEW:
        sb.Append("vec3(cosNormalView)");
        break;
      case FixedFunctionSource.UNDEFINED:
        sb.Append("vec3(1)");
        break;
      default: throw new ArgumentOutOfRangeException();
    }
  }

  private static bool IsInRange_(FixedFunctionSource value,
                                 FixedFunctionSource min,
                                 FixedFunctionSource max,
                                 out int relative) {
    relative = value - min;
    return value >= min && value <= max;
  }

  private void AppendTextureValue_(
      IndentedStringBuilder sb,
      int textureIndex,
      IReadOnlyList<IReadOnlyTexture> textures) {
    var texture = textures[textureIndex];
    var textureName = $"texture{textureIndex}";
    switch (texture.UvType) {
      case UvType.STANDARD:
        GlslUtil.AppendReadColorFromTexture(
            sb,
            textureName,
            $"{GlslConstants.IN_UV_NAME}{texture.UvIndex}",
            texture,
            this.animations_);
        break;
      case UvType.SPHERICAL:
        GlslUtil.AppendReadColorFromTexture(
            sb,
            textureName,
            GlslConstants.IN_SPHERICAL_REFLECTION_UV_NAME,
            texture,
            this.animations_);
        break;
      // TODO: Support linear UVs
      case UvType.LINEAR:
        GlslUtil.AppendReadColorFromTexture(
            sb,
            textureName,
            GlslConstants.IN_LINEAR_REFLECTION_UV_NAME,
            texture,
            this.animations_);
        break;
      default: throw new ArgumentOutOfRangeException();
    }
  }

  private void PrintColorTernaryOperator_(
      IndentedStringBuilder sb,
      IColorValueTernaryOperator ternaryOperator,
      IReadOnlyList<IReadOnlyTexture> textures) {
    sb.Append('(');
    switch (ternaryOperator.ComparisonType) {
      case BoolComparisonType.EQUAL_TO: {
        sb.Append("abs(");
        this.PrintScalarValue_(sb, ternaryOperator.Lhs, textures);
        sb.Append(" - ");
        this.PrintScalarValue_(sb, ternaryOperator.Rhs, textures);
        sb.Append(")");
        sb.Append(" < ");
        sb.Append("(1.0 / 255.0)");
        break;
      }
      case BoolComparisonType.GREATER_THAN: {
        this.PrintScalarValue_(sb, ternaryOperator.Lhs, textures);
        sb.Append(" > ");
        this.PrintScalarValue_(sb, ternaryOperator.Rhs, textures);
        break;
      }
      default:
        throw new ArgumentOutOfRangeException(
            nameof(ternaryOperator.ComparisonType));
    }

    sb.Append(" ? ");
    this.PrintColorValue_(sb, ternaryOperator.TrueValue, textures);
    sb.Append(" : ");
    this.PrintColorValue_(sb, ternaryOperator.FalseValue, textures);
    sb.Append(')');
  }

  private void PrintColorNamedValueSwizzle_(
      IndentedStringBuilder sb,
      IColorNamedValueSwizzle<FixedFunctionSource> swizzle,
      IReadOnlyList<IReadOnlyTexture> textures) {
    this.PrintColorIdentifiedValue_(sb, swizzle.Source, textures);
    sb.Append('.');
    sb.Append(swizzle.SwizzleType switch {
        ColorSwizzle.R => 'r',
        ColorSwizzle.G => 'g',
        ColorSwizzle.B => 'b',
        _              => throw new ArgumentOutOfRangeException()
    });
  }

  private void PrintColorValueSwizzle_(
      IndentedStringBuilder sb,
      IColorValueSwizzle swizzle,
      IReadOnlyList<IReadOnlyTexture> textures) {
    this.PrintColorValue_(sb, swizzle.Source, textures, WrapType.ALWAYS);
    sb.Append('.');
    sb.Append(char.ToLowerInvariant(swizzle.SwizzleType.ToString()[0]));
  }
}