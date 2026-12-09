using System;
using System.Collections.Generic;
using System.Linq;

using fin.language.equations.fixedFunction;
using fin.math.interpolation;
using fin.model;

using grezzo.schema.cmb;
using grezzo.schema.cmb.luts;
using grezzo.schema.cmb.mats;

namespace grezzo.material;

public static class CmbLutEvaluator {
  public readonly record struct SpecularLutFit(
      float PeakIntensity,
      float Shininess);

  public static bool TryGetLutSet(
      Luts? cmbLuts,
      Sampler sampler,
      out LutSet lutSet) {
    var luts = cmbLuts?.luts;
    if (luts == null || sampler.index < 0 || sampler.index >= luts.Length) {
      lutSet = null!;
      return false;
    }

    lutSet = luts[sampler.index];
    return lutSet.Keyframes.Length > 0;
  }

  public static bool IsDirectionalSpecularInput(LutInput input)
    => input is not LutInput.CosNormalView;

  public static float Evaluate(LutSet lut, Sampler sampler, float u) {
    var kfs = lut.Keyframes;
    if (kfs.Length == 0) {
      return Math.Clamp(sampler.scale, 0f, 1f);
    }

    var clampedU = Math.Clamp(u, 0f, 1f);
    var frame = clampedU * 255f;

    float rawValue;
    if (frame <= kfs[0].Frame) {
      rawValue = kfs[0].Value;
    } else if (frame >= kfs[^1].Frame) {
      rawValue = kfs[^1].Value;
    } else {
      rawValue = kfs[^1].Value;
      for (var i = 0; i < kfs.Length - 1; ++i) {
        var k0 = kfs[i];
        var k1 = kfs[i + 1];
        if (frame <= k1.Frame) {
          if (k1.Frame <= k0.Frame) {
            rawValue = k0.Value;
          } else {
            rawValue = HermiteInterpolationUtil.InterpolateFloats(
                k0.Frame,
                k0.Value,
                k0.OutSlope,
                k1.Frame,
                k1.Value,
                k1.InSlope,
                frame);
          }
          break;
        }
      }
    }

    return Math.Clamp(rawValue * sampler.scale, 0f, 1f);
  }

  public static SpecularLutFit AnalyzeDirectionalSpecular(
      LutSet lut,
      Sampler sampler) {
    Span<float> samples = stackalloc float[256];
    var peak = 0f;
    var peakIdx = 255;
    for (var i = 0; i < 256; ++i) {
      var val = Evaluate(lut, sampler, i / 255f);
      samples[i] = val;
      if (val >= peak) {
        peak = val;
        peakIdx = i;
      }
    }

    if (peak <= 0.001f) {
      return new SpecularLutFit(0f, MaterialConstants.DISABLED_SHININESS);
    }

    var halfTarget = 0.5f * peak;
    var uHalf = 0f;
    for (var i = peakIdx - 1; i >= 0; --i) {
      if (samples[i] <= halfTarget) {
        var denom = samples[i + 1] - samples[i];
        var t = denom > 1e-5f ? (halfTarget - samples[i]) / denom : 0f;
        uHalf = (i + t) / 255f;
        break;
      }
    }

    var dotHalf = sampler.input == LutInput.CosNormalHalf
        ? MathF.Max(2f * uHalf * uHalf - 1f, 1e-4f)
        : MathF.Max(uHalf, 1e-4f);
    dotHalf = MathF.Min(dotHalf, 0.9999f);

    var shininess = Math.Clamp(MathF.Log(0.5f) / MathF.Log(dotHalf), 2f, 128f);
    return new SpecularLutFit(peak, shininess);
  }

  public static (IColorValue Color, IScalarValue Scalar) BuildCosNormalViewCurve(
      IFixedFunctionEquations<FixedFunctionSource> equations,
      Sampler sampler,
      LutSet lut) {
    var cOps = equations.ColorOps;
    var sOps = equations.ScalarOps;

    Span<float> samples = stackalloc float[256];
    var minVal = float.MaxValue;
    var maxVal = float.MinValue;
    var sum = 0f;
    for (var i = 0; i < 256; ++i) {
      var val = Evaluate(lut, sampler, i / 255f);
      samples[i] = val;
      minVal = MathF.Min(minVal, val);
      maxVal = MathF.Max(maxVal, val);
      sum += val;
    }

    if (maxVal - minVal <= 0.01f) {
      var constantVal = sum / 256f;
      return (equations.CreateColorConstant(constantVal),
              equations.CreateScalarConstant(constantVal));
    }

    // Collect breakpoints in [0, 1] matching LUT keyframes when sparse.
    var breakpoints = new List<float> { 0f };
    foreach (var kf in lut.Keyframes) {
      var u = kf.Frame / 255f;
      if (u > 0.02f && u < 0.98f && u - breakpoints[^1] >= 0.02f) {
        breakpoints.Add(u);
      }
    }
    breakpoints.Add(1f);

    if (breakpoints.Count > 6) {
      breakpoints = [0f, 0.2f, 0.4f, 0.6f, 0.8f, 1f];
    }

    var segments = new List<(float X0, float X1, float Slope, float Intercept)>();
    for (var i = 0; i < breakpoints.Count - 1; ++i) {
      var x0 = breakpoints[i];
      var x1 = breakpoints[i + 1];
      var y0 = Evaluate(lut, sampler, x0);
      var y1 = Evaluate(lut, sampler, x1);
      var slope = (y1 - y0) / (x1 - x0);
      var intercept = y0 - slope * x0;

      if (segments.Count > 0) {
        var prev = segments[^1];
        if (MathF.Abs(prev.Slope - slope) < 0.02f &&
            MathF.Abs(prev.Intercept - intercept) < 0.01f) {
          segments[^1] = (prev.X0, x1, prev.Slope, prev.Intercept);
          continue;
        }
      }

      segments.Add((x0, x1, slope, intercept));
    }

    var cosNvScalar =
        equations.CreateOrGetScalarInput(FixedFunctionSource.COS_NORMAL_VIEW);

    IColorValue BuildSegmentExpr((float X0, float X1, float Slope, float Intercept) seg) {
      if (MathF.Abs(seg.Slope) < 1e-4f) {
        return equations.CreateColorConstant(
            Math.Clamp(seg.Slope * ((seg.X0 + seg.X1) * 0.5f) + seg.Intercept, 0f, 1f));
      }

      IScalarValue slopeTerm;
      if (seg.Slope >= 0) {
        slopeTerm = sOps.MultiplyWithConstant(cosNvScalar, seg.Slope);
      } else {
        slopeTerm = sOps.MultiplyWithConstant(cosNvScalar, -seg.Slope);
      }

      IScalarValue scalarExpr;
      if (MathF.Abs(seg.Intercept) < 1e-4f) {
        scalarExpr = seg.Slope >= 0
            ? slopeTerm
            : sOps.MultiplyWithConstant(slopeTerm, -1);
      } else if (seg.Slope >= 0) {
        scalarExpr = sOps.AddWithConstant(slopeTerm, seg.Intercept);
      } else {
        scalarExpr = sOps.Subtract(
            equations.CreateScalarConstant(seg.Intercept),
            slopeTerm);
      }

      scalarExpr.Clamp = true;
      return equations.CreateColor(scalarExpr);
    }

    var current = BuildSegmentExpr(segments[^1]);
    for (var i = segments.Count - 2; i >= 0; --i) {
      var seg = segments[i];
      current = new ColorValueTernaryOperator {
          ComparisonType = BoolComparisonType.GREATER_THAN,
          Lhs = cosNvScalar,
          Rhs = equations.CreateScalarConstant(seg.X1),
          TrueValue = current,
          FalseValue = BuildSegmentExpr(seg),
      };
    }

    var scalarExpr = current is IColorConstant cc
        ? equations.CreateScalarConstant(cc.RValue)
        : current.R;
    return (current, scalarExpr);
  }
}
