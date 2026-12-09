using System;
using System.Collections.Generic;
using System.Linq;

using fin.language.equations.fixedFunction;
using fin.language.equations.fixedFunction.impl;
using fin.model;
using fin.schema.color;
using fin.util.enumerables;

using grezzo.schema.cmb;
using grezzo.schema.cmb.luts;
using grezzo.schema.cmb.mats;

using mats_Material = grezzo.schema.cmb.mats.Material;

namespace grezzo.material;

/// <summary>
///   Shamelessly stolen from https://github.com/naclomi/noclip.website/blob/8b0de601d6d8f596683f0bdee61a9681a42512f9/src/oot3d/render.ts
/// </summary>
public sealed class CmbCombinerGenerator {
  private readonly mats_Material cmbMaterial_;
  private readonly Luts? cmbLuts_;
  private readonly IFixedFunctionMaterial finMaterial_;
  private readonly IFixedFunctionEquations<FixedFunctionSource> equations_;
  private readonly IFixedFunctionRegisters registers_;
  private readonly IColorOps cOps_;
  private readonly IScalarOps sOps_;

  private int constColorIndex_;
  private Rgba32 constColor_;

  private IColorValue previousColor_;
  private IColorValue previousColorBuffer_;
  private IScalarValue previousAlpha_;
  private IScalarValue previousAlphaBuffer_;

  private IColorValue primaryColor_;
  private IScalarValue primaryAlpha_;

  private IColorValue ambientAndDiffuseLightColor_;
  private IScalarValue ambientAndDiffuseLightAlpha_;

  private IColorValue specularLightColor_;
  private IScalarValue specularLightAlpha_;

  private readonly bool hasVertexColors_;

  public CmbCombinerGenerator(mats_Material cmbMaterial,
                              bool hasVertexColors,
                              IFixedFunctionMaterial finMaterial,
                              Luts? cmbLuts = null) {
      this.cmbMaterial_ = cmbMaterial;
      this.cmbLuts_ = cmbLuts;
      this.finMaterial_ = finMaterial;
      this.equations_ = finMaterial.Equations;
      this.registers_ = finMaterial.Registers;

      this.cOps_ = this.equations_.ColorOps;
      this.sOps_ = this.equations_.ScalarOps;

      var bufferColor = cmbMaterial.bufferColor;
      this.previousColorBuffer_ =
          new ColorConstant(bufferColor[0], bufferColor[1], bufferColor[2]);
      this.previousAlphaBuffer_ = new ScalarConstant(bufferColor[3]);

      this.hasVertexColors_ = hasVertexColors;
  }

  // TODO: Color is way too bright in OoT, looks like it expects vertex color
  // based lighting. 
  public void AddCombiners(IReadOnlyList<Combiner?> cmbCombiners) {
      var activeFragSources = cmbCombiners
          .Nonnull()
          .SelectMany(combiner =>
                          combiner.colorSources
                                  .Take(GetActiveSourceCount_(combiner.combinerModeColor))
                                  .Concat(combiner.alphaSources.Take(
                                              GetActiveSourceCount_(
                                                  combiner.combinerModeAlpha))))
          .ToHashSet();

      var usesFragPrimary =
          this.cmbMaterial_.isFragmentLightingEnabled &&
          activeFragSources.Contains(TexCombinerSource.FragmentPrimaryColor);
      var usesFragSecondary =
          this.cmbMaterial_.isFragmentLightingEnabled &&
          activeFragSources.Contains(TexCombinerSource.FragmentSecondaryColor);
      var usesShaderLighting = usesFragPrimary || usesFragSecondary;
      var dependsOnLights =
          this.cmbMaterial_.isVertexLightingEnabled || usesShaderLighting;
      var needsToAddLightingToVertexColor =
          !usesShaderLighting && this.cmbMaterial_.isVertexLightingEnabled;

      this.finMaterial_.Shininess = MaterialConstants.DISABLED_SHININESS;

      if (!dependsOnLights) {
        this.ambientAndDiffuseLightColor_
            = this.equations_.CreateColorConstant(1);
        this.ambientAndDiffuseLightAlpha_
            = this.equations_.CreateScalarConstant(1);
        this.specularLightColor_ = this.equations_.CreateColorConstant(1);
        this.specularLightAlpha_ = this.equations_.CreateScalarConstant(1);
      } else {
        // TODO: Is this lighting calculation right??
        var ambientRgba = this.cmbMaterial_.ambientColor;
        var ambientColor =
            new ColorConstant(ambientRgba.Rf, ambientRgba.Gf, ambientRgba.Bf);
        var ambientAlpha = new ScalarConstant(ambientRgba.Af);

        var diffuseRgba = this.cmbMaterial_.diffuseRgba;
        var diffuseColor =
            new ColorConstant(diffuseRgba.Rf, diffuseRgba.Gf, diffuseRgba.Bf);
        var diffuseAlpha = new ScalarConstant(diffuseRgba.Af);

        var specularRgba0 = this.cmbMaterial_.specular0Color;
        var specularColor0 =
            new ColorConstant(specularRgba0.Rf,
                              specularRgba0.Gf,
                              specularRgba0.Bf);
        var specularAlpha0 = new ScalarConstant(specularRgba0.Af);

        var specularRgba1 = this.cmbMaterial_.specular1Color;
        var specularColor1 =
            new ColorConstant(specularRgba1.Rf,
                              specularRgba1.Gf,
                              specularRgba1.Bf);
        var specularAlpha1 = new ScalarConstant(specularRgba1.Af);

        this.ambientAndDiffuseLightColor_ =
            this.cOps_.Add(
                this.cOps_.Multiply(
                    this.equations_.CreateOrGetColorInput(
                        FixedFunctionSource.LIGHT_AMBIENT_COLOR),
                    ambientColor),
                this.cOps_.Multiply(
                    this.equations_.GetMergedLightDiffuseColor(),
                    diffuseColor));
        this.ambientAndDiffuseLightAlpha_ =
            this.sOps_.Add(
                this.sOps_.Multiply(
                    this.equations_.CreateOrGetScalarInput(
                        FixedFunctionSource.LIGHT_AMBIENT_ALPHA),
                    ambientAlpha),
                this.sOps_.Multiply(
                    this.equations_.GetMergedLightDiffuseAlpha(),
                    diffuseAlpha));

        (this.specularLightColor_, var specularShininess) =
            this.BuildSpecularColor_(
                specularColor0,
                specularRgba0,
                specularColor1,
                specularRgba1);
        if (usesFragSecondary || needsToAddLightingToVertexColor) {
          this.finMaterial_.Shininess = specularShininess;
        }

        if (this.cmbMaterial_.fresnelSelector != FresnelConfig.No &&
            this.cmbMaterial_.fresnelSampler.input == LutInput.CosNormalView &&
            CmbLutEvaluator.TryGetLutSet(this.cmbLuts_,
                                         this.cmbMaterial_.fresnelSampler,
                                         out var fresnelLut)) {
          var (_, fresnelAlphaVal) = CmbLutEvaluator.BuildCosNormalViewCurve(
              this.equations_,
              this.cmbMaterial_.fresnelSampler,
              fresnelLut);
          if (this.cmbMaterial_.fresnelSelector is FresnelConfig.Pri
                                                or FresnelConfig.PriSec) {
            this.ambientAndDiffuseLightAlpha_ =
                this.sOps_.Multiply(this.ambientAndDiffuseLightAlpha_,
                                    fresnelAlphaVal);
          }

          if (this.cmbMaterial_.fresnelSelector is FresnelConfig.Sec
                                                or FresnelConfig.PriSec) {
            this.specularLightAlpha_ = fresnelAlphaVal;
          } else {
            this.specularLightAlpha_ = this.sOps_.Multiply(
                this.equations_.GetMergedLightSpecularAlpha(),
                this.sOps_.Add(specularAlpha0, specularAlpha1));
          }
        } else {
          this.specularLightAlpha_ =
              this.sOps_.Multiply(
                  this.equations_.GetMergedLightSpecularAlpha(),
                  this.sOps_.Add(specularAlpha0, specularAlpha1));
        }
      }

      this.primaryColor_ = this.hasVertexColors_ ? this.equations_.CreateOrGetColorInput(
          FixedFunctionSource.VERTEX_COLOR_0) : this.cOps_.One;
      this.primaryAlpha_ = this.hasVertexColors_ ? this.equations_.CreateOrGetScalarInput(
          FixedFunctionSource.VERTEX_ALPHA_0) : this.sOps_.One;

      if (needsToAddLightingToVertexColor) {
        this.primaryColor_ = this.cOps_.Multiply(
            this.primaryColor_,
            this.cOps_.Add(this.ambientAndDiffuseLightColor_,
                           this.specularLightColor_));
      }

      foreach (var cmbCombiner in cmbCombiners) {
        if (cmbCombiner == null) {
          continue;
        }

        this.AddCombiner_(cmbCombiner);
      }

      this.equations_.CreateColorOutput(
          FixedFunctionSource.OUTPUT_COLOR,
          this.previousColor_ ?? this.cOps_.Zero);
      this.equations_.CreateScalarOutput(
          FixedFunctionSource.OUTPUT_ALPHA,
          this.previousAlpha_ ?? this.sOps_.Zero);
    }

  public void AddCombiner_(Combiner cmbCombiner) {
      this.constColorIndex_ = cmbCombiner.constColorIndex;
      this.constColor_ =
          this.cmbMaterial_.constantColors[this.constColorIndex_];

      // Combine values
      var activeColorCount = GetActiveSourceCount_(cmbCombiner.combinerModeColor);
      var colorSources =
          cmbCombiner.colorSources
                     .Take(activeColorCount)
                     .Zip(cmbCombiner.colorOperands.Take(activeColorCount))
                     .Select(this.GetOppedSourceColor_)
                     .ToArray();
      var newPreviousColor = this.Combine_(
          this.cOps_,
          colorSources,
          cmbCombiner.combinerModeColor,
          cmbCombiner.scaleColor);

      var activeAlphaCount = GetActiveSourceCount_(cmbCombiner.combinerModeAlpha);
      var alphaSources =
          cmbCombiner.alphaSources
                     .Take(activeAlphaCount)
                     .Zip(cmbCombiner.alphaOperands.Take(activeAlphaCount))
                     .Select(this.GetOppedSourceAlpha_)
                     .ToArray();
      var newPreviousAlpha = this.Combine_(
          this.sOps_,
          alphaSources,
          cmbCombiner.combinerModeAlpha,
          cmbCombiner.scaleAlpha);

      // Get buffer
      var newPreviousColorBuffer = cmbCombiner.bufferColor switch {
          TexBufferSource.PreviousBuffer => this.previousColorBuffer_,
          TexBufferSource.Previous       => this.previousColor_,
          _                              => throw new ArgumentOutOfRangeException()
      };
      var newPreviousAlphaBuffer = cmbCombiner.bufferAlpha switch {
          TexBufferSource.PreviousBuffer => this.previousAlphaBuffer_,
          TexBufferSource.Previous       => this.previousAlpha_,
          _                              => throw new ArgumentOutOfRangeException()
      };

      this.previousColor_ = newPreviousColor;
      if (newPreviousColor != null) {
        newPreviousColor.Clamp = true;
      }

      this.previousColorBuffer_ = newPreviousColorBuffer;
      this.previousAlpha_ = newPreviousAlpha;
      this.previousAlphaBuffer_ = newPreviousAlphaBuffer;
    }

  private IColorValue GetOppedSourceColor_(
      (TexCombinerSource combinerSource, TexCombinerColorOp colorOp) input) {
      var (combinerSource, colorOp) = input;

      if (colorOp is TexCombinerColorOp.Color
                     or TexCombinerColorOp.OneMinusColor) {
        var colorValue = this.GetColorValue_(combinerSource);

        if (colorOp is TexCombinerColorOp.OneMinusColor) {
          colorValue = this.cOps_.Subtract(this.cOps_.One, colorValue);
        }

        return colorValue;
      }

      var channelValue = this.GetScalarValue_(
          combinerSource,
          this.GetChannelAndIsOneMinus_(
              (TexCombinerAlphaOp) colorOp));
      return new ColorWrapper(channelValue);
    }

  private IScalarValue GetOppedSourceAlpha_(
      (TexCombinerSource combinerSource, TexCombinerAlphaOp alphaOp) input)
    => this.GetScalarValue_(input.combinerSource,
                            this.GetChannelAndIsOneMinus_(input.alphaOp));

  private IColorValue GetColorValue_(TexCombinerSource combinerSource)
    => combinerSource switch {
        TexCombinerSource.Texture0 => this.equations_.CreateOrGetColorInput(
            FixedFunctionSource.TEXTURE_COLOR_0),
        TexCombinerSource.Texture1 => this.equations_.CreateOrGetColorInput(
            FixedFunctionSource.TEXTURE_COLOR_1),
        TexCombinerSource.Texture2 => this.equations_.CreateOrGetColorInput(
            FixedFunctionSource.TEXTURE_COLOR_2),
        TexCombinerSource.Texture3 => this.equations_.CreateOrGetColorInput(
            FixedFunctionSource.TEXTURE_COLOR_3),
        TexCombinerSource.Constant =>
            this.registers_.GetOrCreateColorRegister(
                $"3dsColor{this.constColorIndex_}",
                this.equations_.CreateColorConstant(
                    this.constColor_.Rf,
                    this.constColor_.Gf,
                    this.constColor_.Bf)),
        TexCombinerSource.PrimaryColor   => this.primaryColor_,
        TexCombinerSource.Previous       => this.previousColor_,
        TexCombinerSource.PreviousBuffer => this.previousColorBuffer_,
        TexCombinerSource.FragmentPrimaryColor => this
            .ambientAndDiffuseLightColor_,
        TexCombinerSource.FragmentSecondaryColor => this.specularLightColor_,
        _                                        => throw new ArgumentOutOfRangeException(nameof(combinerSource), combinerSource, null)
    };

  private IScalarValue GetScalarValue_(
      TexCombinerSource combinerSource,
      (Channel, bool) channelAndIsOneMinus) {
      IScalarValue channelValue;

      var (channel, isOneMinus) = channelAndIsOneMinus;
      if (channel != Channel.A) {
        var colorValue = this.GetColorValue_(combinerSource);
        channelValue = channel switch {
            Channel.R => colorValue.R,
            Channel.G => colorValue.G,
            Channel.B => colorValue.B,
            _         => throw new ArgumentOutOfRangeException()
        };
      } else {
        channelValue = combinerSource switch {
            TexCombinerSource.Texture0 =>
                this.equations_.CreateOrGetScalarInput(
                    FixedFunctionSource.TEXTURE_ALPHA_0),
            TexCombinerSource.Texture1 =>
                this.equations_.CreateOrGetScalarInput(
                    FixedFunctionSource.TEXTURE_ALPHA_1),
            TexCombinerSource.Texture2 =>
                this.equations_.CreateOrGetScalarInput(
                    FixedFunctionSource.TEXTURE_ALPHA_2),
            TexCombinerSource.Texture3 =>
                this.equations_.CreateOrGetScalarInput(
                    FixedFunctionSource.TEXTURE_ALPHA_3),
            TexCombinerSource.Constant =>
                this.registers_.GetOrCreateScalarRegister(
                    $"3dsAlpha{this.constColorIndex_}",
                    this.equations_.CreateScalarConstant(
                        this.constColor_.Af)),
            TexCombinerSource.PrimaryColor   => this.primaryAlpha_,
            TexCombinerSource.Previous       => this.previousAlpha_,
            TexCombinerSource.PreviousBuffer => this.previousAlphaBuffer_,
            TexCombinerSource.FragmentPrimaryColor => this
                .ambientAndDiffuseLightAlpha_,
            TexCombinerSource.FragmentSecondaryColor =>
                this.specularLightAlpha_,
        };
      }

      if (isOneMinus) {
        channelValue = this.sOps_.Subtract(this.sOps_.One, channelValue);
      }

      return channelValue;
    }

  private enum Channel {
    R,
    G,
    B,
    A
  }

  private (Channel, bool) GetChannelAndIsOneMinus_(
      TexCombinerAlphaOp scalarOp)
    => scalarOp switch {
        TexCombinerAlphaOp.Red           => (Channel.R, false),
        TexCombinerAlphaOp.OneMinusRed   => (Channel.R, true),
        TexCombinerAlphaOp.Green         => (Channel.G, false),
        TexCombinerAlphaOp.OneMinusGreen => (Channel.G, true),
        TexCombinerAlphaOp.Blue          => (Channel.B, false),
        TexCombinerAlphaOp.OneMinusBlue  => (Channel.B, true),
        TexCombinerAlphaOp.Alpha         => (Channel.A, false),
        TexCombinerAlphaOp.OneMinusAlpha => (Channel.A, true),
    };

  private TValue Combine_<TValue, TConstant>(
      IFixedFunctionOps<TValue, TConstant> fixedFunctionOps,
      IReadOnlyList<TValue> sources,
      TexCombineMode combineMode,
      TexCombineScale combineScale)
      where TValue : IValue<TValue>
      where TConstant : IConstant<TValue>, TValue {
      // TODO: Implement dot-product ones
      var combinedValue = combineMode switch {
          TexCombineMode.Replace => sources[0],
          TexCombineMode.Modulate => fixedFunctionOps.Multiply(
              sources[0],
              sources[1]),
          TexCombineMode.Add => fixedFunctionOps.Add(sources[0], sources[1]),
          TexCombineMode.AddSigned => fixedFunctionOps.Subtract(
              fixedFunctionOps.Add(sources[0], sources[1]),
              fixedFunctionOps.Half),
          TexCombineMode.Subtract => fixedFunctionOps.Subtract(
              sources[0],
              sources[1]),
          TexCombineMode.MultAdd => fixedFunctionOps.Add(
              fixedFunctionOps.Multiply(sources[0], sources[1]),
              sources[2]),
          TexCombineMode.AddMult => this.AddMult_(fixedFunctionOps, sources),
          TexCombineMode.Interpolate => fixedFunctionOps.Add(
              fixedFunctionOps.Multiply(sources[0],
                                        fixedFunctionOps.Subtract(
                                            fixedFunctionOps.One,
                                            sources[2])),
              fixedFunctionOps.Multiply(sources[1], sources[2])),
          _ => throw new NotImplementedException()
      };

      return combineScale switch {
          TexCombineScale.One => combinedValue,
          TexCombineScale.Two => fixedFunctionOps.MultiplyWithConstant(
              combinedValue,
              2),
          TexCombineScale.Four => fixedFunctionOps.MultiplyWithConstant(
              combinedValue,
              4),
          _ => throw new ArgumentOutOfRangeException(nameof(combineScale), combineScale, null)
      };
    }

  private TValue AddMult_<TValue, TConstant>(
      IFixedFunctionOps<TValue, TConstant> fixedFunctionOps,
      IReadOnlyList<TValue> sources
  ) where TValue : IValue<TValue>
    where TConstant : IConstant<TValue>, TValue {
      var addedValue = fixedFunctionOps.Add(sources[0], sources[1]);
      if (addedValue is IColorValue colorValue) {
        colorValue.Clamp = true;
      }

      var value = fixedFunctionOps.Multiply(addedValue, sources[2]);

      return value;
    }

  private (IColorValue SpecularColor, float Shininess) BuildSpecularColor_(
      IColorConstant specularColor0,
      Rgba32 specularRgba0,
      IColorConstant specularColor1,
      Rgba32 specularRgba1) {
    IColorValue? totalSpecular = null;
    var weightedShininess = 0f;
    var totalWeight = 0f;

    void AddDistributionLayer(
        bool enabled,
        Sampler sampler,
        IColorConstant specColor,
        Rgba32 specRgba) {
      if (!enabled) {
        return;
      }

      var specMagnitude = MathF.Max(specRgba.Rf, MathF.Max(specRgba.Gf, specRgba.Bf));
      if (specMagnitude <= 0f) {
        return;
      }

      IColorValue layerColor;
      if (CmbLutEvaluator.TryGetLutSet(this.cmbLuts_, sampler, out var lutSet)) {
        if (CmbLutEvaluator.IsDirectionalSpecularInput(sampler.input)) {
          var fit = CmbLutEvaluator.AnalyzeDirectionalSpecular(lutSet, sampler);
          if (fit.PeakIntensity <= 0f) {
            return;
          }

          layerColor = this.cOps_.MultiplyWithConstant(
              this.cOps_.Multiply(
                  this.equations_.GetMergedLightSpecularColor(),
                  specColor),
              fit.PeakIntensity);
          var w = fit.PeakIntensity * specMagnitude;
          weightedShininess += w * fit.Shininess;
          totalWeight += w;
        } else {
          var (rimColor, _) = CmbLutEvaluator.BuildCosNormalViewCurve(
              this.equations_,
              sampler,
              lutSet);
          var litEnvColor = this.cOps_.Add(
              this.equations_.CreateOrGetColorInput(
                  FixedFunctionSource.LIGHT_AMBIENT_COLOR),
              this.equations_.GetMergedLightDiffuseColor());
          layerColor = this.cOps_.Multiply(
              this.cOps_.Multiply(litEnvColor, specColor),
              rimColor);
        }
      } else {
        layerColor = this.cOps_.Multiply(
            this.equations_.GetMergedLightSpecularColor(),
            specColor);
        weightedShininess += specMagnitude * MaterialConstants.DEFAULT_SHININESS;
        totalWeight += specMagnitude;
      }

      totalSpecular = totalSpecular == null
          ? layerColor
          : this.cOps_.Add(totalSpecular, layerColor);
    }

    AddDistributionLayer(this.cmbMaterial_.isDistribution0Enabled,
                         this.cmbMaterial_.distibution0Sampler,
                         specularColor0,
                         specularRgba0);
    AddDistributionLayer(this.cmbMaterial_.isDistribution1Enabled,
                         this.cmbMaterial_.distibution1Sampler,
                         specularColor1,
                         specularRgba1);

    var shininess = totalWeight > 0f
        ? weightedShininess / totalWeight
        : MaterialConstants.DISABLED_SHININESS;
    return (totalSpecular ?? this.cOps_.Zero, shininess);
  }

  private static int GetActiveSourceCount_(TexCombineMode combineMode)
    => combineMode switch {
        TexCombineMode.Replace => 1,
        TexCombineMode.Modulate
            or TexCombineMode.Add
            or TexCombineMode.AddSigned
            or TexCombineMode.Subtract
            or TexCombineMode.DotProduct3Rgb
            or TexCombineMode.DotProduct3Rgba => 2,
        TexCombineMode.Interpolate
            or TexCombineMode.MultAdd
            or TexCombineMode.AddMult => 3,
        _ => 3
    };
}