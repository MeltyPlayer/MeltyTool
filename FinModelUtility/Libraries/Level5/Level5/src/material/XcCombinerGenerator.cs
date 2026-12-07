using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Numerics;
using System.Text;
using fin.io;
using fin.language.equations.fixedFunction;
using fin.language.equations.fixedFunction.impl;
using fin.model;
using level5.decompression;
using level5.schema;
using schema.binary;

namespace level5.material;

public sealed record XcShaderLibrary(
    IReadOnlyDictionary<uint, (string Name, CmbStage[] Stages)> Programs,
    IReadOnlyDictionary<int, Lut> Luts);

/// <summary>
///   Generates Fin fixed-function materials from Level-5 3DS PICA200 shader programs,
///   <c>.cmb</c> (<c>CMBC00</c>) combiner stages, <c>.mtr</c> (<c>MTRC00</c>) parameters,
///   and <c>.lut</c> (<c>LUTC00</c>) lighting curves.
///   Matches the vertex-shader primary color scaling (c92.z = 0.5 / c93.z = 0.5 in
///   <c>fix.xr/SHD000..SHD003.shdc</c>), material lighting packing at ExeFS VA 0x0022B75C
///   (file 0x13B75C) / 0x0030ED68 (file 0x21ED68), LUT loading at VA 0x002263DC
///   (file 0x1363DC) / 0x002487CC (file 0x1587CC), and TEXENV setup at VA 0x0022BFB0
///   (file 0x13BFB0).
/// </summary>
public sealed class XcCombinerGenerator {
  private static readonly ConcurrentDictionary<string, XcShaderLibrary> FixXrCache = new();
  private static readonly IReadOnlyDictionary<uint, (string Name, CmbStage[] Stages)> BuiltInPrograms = BuildBuiltInPrograms();
  // In vs1/fix.xr, 001.lut..003.lut are constant 0.5 across all 256 samples.
  private static readonly IReadOnlyDictionary<int, Lut> BuiltInLuts = new Dictionary<int, Lut> {
      [1] = Lut.CreateConstant(0.5f),
      [2] = Lut.CreateConstant(0.5f),
      [3] = Lut.CreateConstant(0.5f),
  };

  public XcShaderLibrary ResolveShaderLibrary(
      IReadOnlyTreeDirectory modelDirectory) {
    var dir = modelDirectory;
    for (var depth = 0; depth < 4 && dir != null; depth++) {
      if (dir.TryToGetExistingFile("fix.xr", out var fixXrFile)) {
        return FixXrCache.GetOrAdd(fixXrFile.FullPath, _ => LoadShaderLibraryFromFixXr(fixXrFile));
      }
      dir = dir.TryGetParent(out var parent) ? parent : null;
    }

    return new XcShaderLibrary(BuiltInPrograms, BuiltInLuts);
  }

  public IReadOnlyDictionary<uint, (string Name, CmbStage[] Stages)> ResolvePrograms(
      IReadOnlyTreeDirectory modelDirectory)
    => this.ResolveShaderLibrary(modelDirectory).Programs;

  public IMaterial GenerateMaterial(
      IModel finModel,
      string materialName,
      uint shaderProgramHash,
      Mtr? mtr,
      IReadOnlyList<ITexture> textures,
      IReadOnlyDictionary<uint, (string Name, CmbStage[] Stages)> programs,
      IReadOnlyDictionary<int, Lut>? luts = null) {
    if (!programs.TryGetValue(shaderProgramHash, out var program) &&
        !BuiltInPrograms.TryGetValue(shaderProgramHash, out program)) {
      var fallback = textures.Count > 0
          ? (IMaterial) finModel.MaterialManager.AddTextureMaterial(textures[0])
          : finModel.MaterialManager.AddNullMaterial();
      fallback.Name = materialName;
      fallback.CullingMode = CullingMode.SHOW_BOTH;
      fallback.Shininess = 0;
      return fallback;
    }

    var finMaterial = finModel.MaterialManager.AddFixedFunctionMaterial();
    finMaterial.Name = materialName;
    finMaterial.CullingMode = CullingMode.SHOW_BOTH;

    var eqs = finMaterial.Equations;
    var cOps = eqs.ColorOps;
    var sOps = eqs.ScalarOps;

    var texUsed = new bool[4];
    foreach (var stage in program.Stages) {
      foreach (var src in stage.RgbSources) {
        MarkTextureUsed(src, texUsed);
      }
      foreach (var src in stage.AlphaSources) {
        MarkTextureUsed(src, texUsed);
      }
    }
    for (var i = 0; i < 4 && i < textures.Count; i++) {
      if (texUsed[i]) {
        finMaterial.SetTextureSource(i, textures[i]);
      }
    }

    var ambient = mtr?.Ambient ?? new Vector3(0.2f);
    var emission = mtr?.Emission ?? Vector3.Zero;
    var diffuse = mtr?.Diffuse ?? new Vector3(0.8f);
    var specular0 = mtr?.Specular0 ?? Vector3.Zero;
    var isToonShader = program.Name.StartsWith("#FIX_TON", StringComparison.Ordinal);
    var isFlatToonShader = isToonShader && diffuse == Vector3.Zero;
    var usesRealSpecular = !isToonShader && specular0 != Vector3.Zero;
    finMaterial.Shininess = usesRealSpecular ? 20f : 0f;

    IColorValue? lazyFragPrimColor = null;
    IColorValue? lazyFragSecColor = null;
    IColorValue? lazyPrimColor = null;
    IScalarValue? lazyPrimAlpha = null;

    IColorValue GetFragPrimColor() {
      if (lazyFragPrimColor != null) {
        return lazyFragPrimColor;
      }

      IColorValue? sum = null;
      // ExeFS VA 0x002391EC / 0x00197688 / 0x003072DC -> 0x003A7A5C:
      // SceneAmbient defaults to (0, 0, 0) in PLvsPW, so GPUREG_LIGHTENV_AMBIENT
      // (clamp01(Emission + SceneAmbient * Mtr.Ambient) at VA 0x0030ED68) is zeroed
      // to Emission. Character/expression .xc archives retain arbitrary unmatched
      // Mtr.Ambient presets on flat toon materials (Diffuse == 0).
      if (!isFlatToonShader && ambient != Vector3.Zero) {
        sum = AddColor(
            sum,
            cOps.Multiply(
                eqs.CreateOrGetColorInput(FixedFunctionSource.LIGHT_AMBIENT_COLOR),
                ToColorConstant(ambient)));
      }
      if (diffuse != Vector3.Zero) {
        sum = AddColor(
            sum,
            cOps.Multiply(
                eqs.GetMergedLightDiffuseColor(),
                ToColorConstant(diffuse)));
      }
      if (emission != Vector3.Zero) {
        sum = AddColor(sum, ToColorConstant(emission));
      }

      return lazyFragPrimColor = sum ?? ColorConstant.ZERO;
    }

    IColorValue GetFragSecColor() {
      if (lazyFragSecColor != null) {
        return lazyFragSecColor;
      }

      if (specular0 == Vector3.Zero) {
        return lazyFragSecColor = ColorConstant.ZERO;
      }

      // ExeFS VA 0x002263DC (file 0x1363DC) / 0x0030EC44..0x0030EFB0:
      // Toon combiners (#FIX_TON_*) sample D0 LUT via mtr.LutSelects[0] when Diffuse == 0.
      // When D0 is constant across all angles (e.g. fix.xr 001..003.lut = 0.5), FragSec
      // has no normal dependence and evaluates flatly as specular0 * lut.ConstantValue.
      var resolvedLuts = luts ?? BuiltInLuts;
      if (isFlatToonShader) {
        var lutIndex = mtr?.LutSelects[0] ?? 2;
        if (resolvedLuts.TryGetValue(lutIndex, out var lut) && lut.IsConstant) {
          return lazyFragSecColor = ToColorConstant(specular0 * lut.ConstantValue);
        }
        return lazyFragSecColor =
            cOps.Multiply(eqs.GetMergedLightDiffuseColor(), ToColorConstant(specular0));
      }

      return lazyFragSecColor =
          cOps.Multiply(eqs.GetMergedLightSpecularColor(), ToColorConstant(specular0));
    }

    IColorValue GetPrimColor() {
      if (lazyPrimColor != null) {
        return lazyPrimColor;
      }
      var vtxColor = eqs.CreateOrGetColorInput(FixedFunctionSource.VERTEX_COLOR_0);
      if (isFlatToonShader) {
        return vtxColor;
      }
      return lazyPrimColor = cOps.MultiplyWithScalar(vtxColor, new ScalarConstant(0.5f));
    }

    IScalarValue GetPrimAlpha() {
      if (lazyPrimAlpha != null) {
        return lazyPrimAlpha;
      }
      var vtxAlpha = eqs.CreateOrGetScalarInput(FixedFunctionSource.VERTEX_ALPHA_0);
      return lazyPrimAlpha = sOps.Multiply(vtxAlpha, new ScalarConstant(0.5f));
    }

    IColorValue? AddColor(IColorValue? acc, IColorValue term)
      => acc == null ? term : cOps.Add(acc, term);

    IColorValue ResolveColorOperand(
        CmbSource src,
        CmbRgbOperand opnd,
        IColorValue prevColor,
        IScalarValue prevAlpha,
        IColorValue prevBufColor,
        IScalarValue prevBufAlpha,
        IColorValue stageConstColor,
        IScalarValue stageConstAlpha) {
      if (opnd is CmbRgbOperand.Alpha or CmbRgbOperand.OneMinusAlpha) {
        var alpha = ResolveAlphaSource(src, prevAlpha, prevBufAlpha, stageConstAlpha);
        if (opnd == CmbRgbOperand.OneMinusAlpha) {
          alpha = sOps.Subtract(ScalarConstant.ONE, alpha);
        }
        return eqs.CreateColor(alpha);
      }

      var baseColor = src switch {
          CmbSource.Previous => prevColor,
          CmbSource.Constant => stageConstColor,
          CmbSource.PrimaryColor => GetPrimColor(),
          CmbSource.Texture0 => eqs.CreateOrGetColorInput(FixedFunctionSource.TEXTURE_COLOR_0),
          CmbSource.Texture1 => eqs.CreateOrGetColorInput(FixedFunctionSource.TEXTURE_COLOR_1),
          CmbSource.Texture2 => eqs.CreateOrGetColorInput(FixedFunctionSource.TEXTURE_COLOR_2),
          CmbSource.Texture3 => eqs.CreateOrGetColorInput(FixedFunctionSource.TEXTURE_COLOR_3),
          CmbSource.FragmentPrimaryColor => GetFragPrimColor(),
          CmbSource.FragmentSecondaryColor => GetFragSecColor(),
          CmbSource.PreviousBuffer => prevBufColor,
          _ => ColorConstant.ONE,
      };

      return opnd switch {
          CmbRgbOperand.Color => baseColor,
          CmbRgbOperand.OneMinusColor => cOps.Subtract(ColorConstant.ONE, baseColor),
          CmbRgbOperand.Red => eqs.CreateColor(baseColor.R),
          CmbRgbOperand.OneMinusRed => eqs.CreateColor(sOps.Subtract(ScalarConstant.ONE, baseColor.R)),
          CmbRgbOperand.Green => eqs.CreateColor(baseColor.G),
          CmbRgbOperand.OneMinusGreen => eqs.CreateColor(sOps.Subtract(ScalarConstant.ONE, baseColor.G)),
          CmbRgbOperand.Blue => eqs.CreateColor(baseColor.B),
          CmbRgbOperand.OneMinusBlue => eqs.CreateColor(sOps.Subtract(ScalarConstant.ONE, baseColor.B)),
          _ => baseColor,
      };
    }

    IScalarValue ResolveAlphaSource(
        CmbSource src,
        IScalarValue prevAlpha,
        IScalarValue prevBufAlpha,
        IScalarValue stageConstAlpha) {
      return src switch {
          CmbSource.Previous => prevAlpha,
          CmbSource.Constant => stageConstAlpha,
          CmbSource.PrimaryColor => GetPrimAlpha(),
          CmbSource.Texture0 => eqs.CreateOrGetScalarInput(FixedFunctionSource.TEXTURE_ALPHA_0),
          CmbSource.Texture1 => eqs.CreateOrGetScalarInput(FixedFunctionSource.TEXTURE_ALPHA_1),
          CmbSource.Texture2 => eqs.CreateOrGetScalarInput(FixedFunctionSource.TEXTURE_ALPHA_2),
          CmbSource.Texture3 => eqs.CreateOrGetScalarInput(FixedFunctionSource.TEXTURE_ALPHA_3),
          // PICA200 ambient/emission alpha is unattenuated (1.0) in 0x01C0.
          CmbSource.FragmentPrimaryColor => ScalarConstant.ONE,
          CmbSource.FragmentSecondaryColor => ScalarConstant.ZERO,
          CmbSource.PreviousBuffer => prevBufAlpha,
          _ => ScalarConstant.ONE,
      };
    }

    IScalarValue ResolveAlphaOperand(
        CmbSource src,
        CmbAlphaOperand opnd,
        IColorValue prevColor,
        IScalarValue prevAlpha,
        IColorValue prevBufColor,
        IScalarValue prevBufAlpha,
        IColorValue stageConstColor,
        IScalarValue stageConstAlpha) {
      IScalarValue channel;
      if (opnd is CmbAlphaOperand.Alpha or CmbAlphaOperand.OneMinusAlpha) {
        channel = ResolveAlphaSource(src, prevAlpha, prevBufAlpha, stageConstAlpha);
      } else {
        var rgb = ResolveColorOperand(
            src,
            CmbRgbOperand.Color,
            prevColor,
            prevAlpha,
            prevBufColor,
            prevBufAlpha,
            stageConstColor,
            stageConstAlpha);
        channel = opnd switch {
            CmbAlphaOperand.Red or CmbAlphaOperand.OneMinusRed => rgb.R,
            CmbAlphaOperand.Green or CmbAlphaOperand.OneMinusGreen => rgb.G,
            CmbAlphaOperand.Blue or CmbAlphaOperand.OneMinusBlue => rgb.B,
            _ => ScalarConstant.ONE,
        };
      }

      var isOneMinus = opnd is CmbAlphaOperand.OneMinusAlpha
                           or CmbAlphaOperand.OneMinusRed
                           or CmbAlphaOperand.OneMinusGreen
                           or CmbAlphaOperand.OneMinusBlue;
      return isOneMinus ? sOps.Subtract(ScalarConstant.ONE, channel) : channel;
    }

    IColorValue prevColor = ColorConstant.ONE;
    IScalarValue prevAlpha = ScalarConstant.ONE;
    IColorValue prevBufColor = ColorConstant.ONE;
    IScalarValue prevBufAlpha = ScalarConstant.ONE;

    foreach (var stage in program.Stages) {
      var cr = (stage.ConstRgba & 0xFF) / 255f;
      var cg = ((stage.ConstRgba >> 8) & 0xFF) / 255f;
      var cb = ((stage.ConstRgba >> 16) & 0xFF) / 255f;
      var ca = ((stage.ConstRgba >> 24) & 0xFF) / 255f;
      var stageConstColor = new ColorConstant(cr, cg, cb);
      var stageConstAlpha = new ScalarConstant(ca);

      var rgbArgs = new IColorValue[3];
      for (var i = 0; i < 3; i++) {
        rgbArgs[i] = ResolveColorOperand(
            stage.RgbSources[i],
            stage.RgbOperands[i],
            prevColor,
            prevAlpha,
            prevBufColor,
            prevBufAlpha,
            stageConstColor,
            stageConstAlpha);
      }

      var alphaArgs = new IScalarValue[3];
      for (var i = 0; i < 3; i++) {
        alphaArgs[i] = ResolveAlphaOperand(
            stage.AlphaSources[i],
            stage.AlphaOperands[i],
            prevColor,
            prevAlpha,
            prevBufColor,
            prevBufAlpha,
            stageConstColor,
            stageConstAlpha);
      }

      var outColor = EvaluateColorOp(cOps, sOps, eqs, stage.RgbOp, rgbArgs);
      if (stage.RgbScale != 1) {
        outColor = cOps.MultiplyWithScalar(outColor, new ScalarConstant(stage.RgbScale));
      }

      var outAlpha = EvaluateAlphaOp(sOps, stage.AlphaOp, alphaArgs);
      if (stage.AlphaScale != 1) {
        outAlpha = sOps.Multiply(outAlpha, new ScalarConstant(stage.AlphaScale));
      }

      if (stage.RgbBufferUpdate) {
        prevBufColor = prevColor;
      }
      if (stage.AlphaBufferUpdate) {
        prevBufAlpha = prevAlpha;
      }

      prevColor = outColor;
      prevAlpha = outAlpha;
    }

    eqs.SetOutputColorAlpha((prevColor, prevAlpha));
    return finMaterial;
  }

  private static IColorValue EvaluateColorOp(
      IColorOps cOps,
      IScalarOps sOps,
      IFixedFunctionEquations<FixedFunctionSource> eqs,
      CmbCombineOp op,
      IColorValue[] a) {
    return op switch {
        CmbCombineOp.Replace => a[0],
        CmbCombineOp.Modulate => cOps.Multiply(a[0], a[1]),
        CmbCombineOp.Add => cOps.Add(a[0], a[1]),
        CmbCombineOp.Subtract => cOps.Subtract(a[0], a[1]),
        CmbCombineOp.AddSigned => cOps.Subtract(cOps.Add(a[0], a[1]), new ColorConstant(0.5f)),
        CmbCombineOp.Dot3Rgb or CmbCombineOp.Dot3Rgba => EvalDot3Color(cOps, sOps, eqs, a[0], a[1]),
        CmbCombineOp.Interpolate => cOps.Add(
            cOps.Multiply(a[0], a[2]),
            cOps.Multiply(a[1], cOps.Subtract(ColorConstant.ONE, a[2]))),
        CmbCombineOp.AddMultiply => cOps.Multiply(cOps.Add(a[0], a[1]), a[2]),
        CmbCombineOp.MultiplyAdd => cOps.Add(cOps.Multiply(a[0], a[1]), a[2]),
        _ => a[0],
    };
  }

  private static IScalarValue EvaluateAlphaOp(
      IScalarOps sOps,
      CmbCombineOp op,
      IScalarValue[] a) {
    return op switch {
        CmbCombineOp.Replace => a[0],
        CmbCombineOp.Modulate => sOps.Multiply(a[0], a[1]),
        CmbCombineOp.Add => sOps.Add(a[0], a[1]),
        CmbCombineOp.Subtract => sOps.Subtract(a[0], a[1]),
        CmbCombineOp.AddSigned => sOps.Subtract(sOps.Add(a[0], a[1]), new ScalarConstant(0.5f)),
        CmbCombineOp.Interpolate => sOps.Add(
            sOps.Multiply(a[0], a[2]),
            sOps.Multiply(a[1], sOps.Subtract(ScalarConstant.ONE, a[2]))),
        CmbCombineOp.AddMultiply => sOps.Multiply(sOps.Add(a[0], a[1]), a[2]),
        CmbCombineOp.MultiplyAdd => sOps.Add(sOps.Multiply(a[0], a[1]), a[2]),
        _ => a[0],
    };
  }

  private static IColorValue EvalDot3Color(
      IColorOps cOps,
      IScalarOps sOps,
      IFixedFunctionEquations<FixedFunctionSource> eqs,
      IColorValue lhs,
      IColorValue rhs) {
    var half = new ScalarConstant(0.5f);
    var dr = sOps.Multiply(sOps.Subtract(lhs.R, half), sOps.Subtract(rhs.R, half));
    var dg = sOps.Multiply(sOps.Subtract(lhs.G, half), sOps.Subtract(rhs.G, half));
    var db = sOps.Multiply(sOps.Subtract(lhs.B, half), sOps.Subtract(rhs.B, half));
    var dot = sOps.Multiply(new ScalarConstant(4f), sOps.Add(sOps.Add(dr, dg), db));
    return eqs.CreateColor(dot);
  }

  private static void MarkTextureUsed(CmbSource src, bool[] texUsed) {
    switch (src) {
      case CmbSource.Texture0: texUsed[0] = true; break;
      case CmbSource.Texture1: texUsed[1] = true; break;
      case CmbSource.Texture2: texUsed[2] = true; break;
      case CmbSource.Texture3: texUsed[3] = true; break;
    }
  }

  private static IColorConstant ToColorConstant(Vector3 v) => new ColorConstant(v.X, v.Y, v.Z);

  private static XcShaderLibrary LoadShaderLibraryFromFixXr(
      IReadOnlyStandaloneFile fixXrFile) {
    using var xr = new SchemaBinaryReader(fixXrFile.OpenRead(), Endianness.LittleEndian);
    var fixXc = xr.ReadNew<Xc>();
    var binBytes = fixXc.FilesByExtension[".bin"][0].Data;
    var fixRes = new Level5Decompressor().Decompress(binBytes);

    var strOff = BitConverter.ToUInt16(fixRes, 8) << 2;
    var secOff = BitConverter.ToUInt16(fixRes, 12) << 2;
    var secCnt = BitConverter.ToUInt16(fixRes, 14);

    string ReadStr(int offset) {
      var p = strOff + offset;
      var e = p;
      while (e < fixRes.Length && fixRes[e] != 0) {
        e++;
      }
      return Encoding.ASCII.GetString(fixRes, p, e - p);
    }

    var cmbFiles = fixXc.FilesByExtension[".cmb"];
    var cmbByCrc = new Dictionary<uint, CmbStage[]>();
    var programs = new Dictionary<uint, (string Name, CmbStage[] Stages)>();

    for (var s = 0; s < secCnt; s++) {
      var e = secOff + s * 8;
      var sso = BitConverter.ToUInt16(fixRes, e) << 2;
      var scnt = BitConverter.ToUInt16(fixRes, e + 2);
      var key = BitConverter.ToUInt16(fixRes, e + 4);
      if (key == 0x078) {
        for (var i = 0; i < scnt && i < cmbFiles.Count; i++) {
          var crc = BitConverter.ToUInt32(fixRes, sso + i * 8);
          cmbByCrc[crc] = new Cmb(cmbFiles[i].Data).Stages;
        }
      } else if (key == 0x0BE) {
        for (var i = 0; i < scnt; i++) {
          var io = sso + i * 16;
          var progCrc = BitConverter.ToUInt32(fixRes, io);
          var nameOff = (int) BitConverter.ToUInt32(fixRes, io + 4);
          var cmbCrc = BitConverter.ToUInt32(fixRes, io + 12);
          if (cmbByCrc.TryGetValue(cmbCrc, out var stages)) {
            programs[progCrc] = (ReadStr(nameOff), stages);
          }
        }
      }
    }

    var luts = new Dictionary<int, Lut>();
    foreach (var lutFile in fixXc.FilesByExtension[".lut"]) {
      if (int.TryParse(Path.GetFileNameWithoutExtension(lutFile.Name), out var lutId)) {
        luts[lutId] = Lut.Parse(lutFile.Data);
      }
    }

    return new XcShaderLibrary(programs, luts);
  }

  private static IReadOnlyDictionary<uint, (string Name, CmbStage[] Stages)> BuildBuiltInPrograms() {
    CmbStage S(
        byte r0, byte r1, byte r2, byte ro0, byte ro1, byte ro2, byte rop, byte rsc, bool rbu,
        byte a0, byte a1, byte a2, byte ao0, byte ao1, byte ao2, byte aop, byte asc, bool abu,
        uint rgba) => new(
            [(CmbSource) r0, (CmbSource) r1, (CmbSource) r2],
            [(CmbRgbOperand) ro0, (CmbRgbOperand) ro1, (CmbRgbOperand) ro2],
            (CmbCombineOp) rop,
            (byte) (1 << rsc),
            rbu,
            [(CmbSource) a0, (CmbSource) a1, (CmbSource) a2],
            [(CmbAlphaOperand) ao0, (CmbAlphaOperand) ao1, (CmbAlphaOperand) ao2],
            (CmbCombineOp) aop,
            (byte) (1 << asc),
            abu,
            rgba);

    CmbStage[] cmb00 = [S(1,2,1,0,0,0,1,1,false, 3,2,1,0,0,0,1,1,false, 0xFFFFFFFF)];
    CmbStage[] cmb01 = [S(2,1,1,0,0,0,0,1,false, 2,1,1,0,0,0,0,1,false, 0x7F7F7F7F)];
    CmbStage[] cmb05 = [
        S(1,1,1,0,0,0,0,0,false, 3,4,1,2,2,0,1,0,false, 0xFFFFFFFF),
        S(0,0,0,0,0,0,0,0,false, 3,4,0,4,4,0,9,0,false, 0xFFFFFFFF),
        S(0,0,0,0,0,0,0,0,false, 3,4,0,6,6,0,9,0,false, 0xFFFFFFFF),
        S(2,0,0,0,0,0,0,1,false, 2,0,0,0,0,0,1,1,false, 0xFFFFFFFF),
    ];
    CmbStage[] cmb07 = [S(7,1,1,0,0,0,0,0,false, 7,1,1,0,0,0,0,0,false, 0xFFFFFFFF)];
    CmbStage[] cmb08 = [S(8,1,1,0,0,0,0,0,false, 1,1,1,0,0,0,0,0,false, 0xFFFFFFFF)];
    CmbStage[] cmb09 = [S(2,3,1,0,0,0,1,1,false, 2,1,1,0,0,0,1,1,false, 0xFFFFFFFF)];
    CmbStage[] cmb10 = [S(2,3,1,0,0,0,1,1,false, 2,3,1,0,0,0,1,1,false, 0xFFFFFFFF)];
    CmbStage[] cmb11 = [S(2,4,1,0,0,0,1,1,false, 2,4,1,0,0,0,1,1,false, 0xFFFFFFFF)];
    CmbStage[] cmb12 = [
        S(3,7,1,0,0,0,1,0,false, 3,7,1,0,0,0,1,0,false, 0xFFFFFFFF),
        S(0,2,0,0,0,0,1,1,false, 0,2,0,0,0,0,1,1,false, 0xFFFFFFFF),
        S(0,8,0,0,0,0,2,0,false, 0,0,0,0,0,0,0,0,false, 0xFFFFFFFF),
    ];
    CmbStage[] cmb13 = [
        S(3,7,1,0,0,0,1,0,false, 3,7,1,0,0,0,1,0,false, 0xFFFFFFFF),
        S(0,2,0,0,0,0,1,1,false, 0,2,0,0,0,0,1,1,false, 0xFFFFFFFF),
        S(1,8,0,0,0,0,9,0,false, 0,0,0,0,0,0,0,0,false, 0xFF4C4C4C),
        S(0,8,0,0,0,0,9,0,false, 0,0,0,0,0,0,0,0,false, 0xFFFFFFFF),
    ];
    CmbStage[] cmb17 = [
        S(3,7,1,0,0,0,1,0,false, 3,7,1,0,0,0,1,0,false, 0xFFFFFFFF),
        S(0,2,0,0,0,0,1,1,false, 0,2,0,0,0,0,1,1,false, 0xFFFFFFFF),
    ];
    CmbStage[] cmb19 = [S(2,3,1,0,0,0,1,1,false, 2,1,1,0,0,0,1,1,false, 0xFFFFFFFF)];
    CmbStage[] cmb20 = [
        S(3,1,1,4,0,0,1,0,true,  1,1,1,0,0,0,0,0,false, 0xFF0021C0),
        S(3,1,0,6,0,0,9,0,true,  0,0,0,0,0,0,0,0,false, 0xFF71C646),
        S(3,1,0,8,0,0,9,0,false, 0,0,0,0,0,0,0,0,false, 0xFF931800),
        S(2,0,0,0,0,0,1,1,false, 2,0,0,0,0,0,0,1,false, 0xFFFFFFFF),
    ];
    CmbStage[] cmb22 = [
        S(7,8,3,0,0,0,8,0,false, 7,8,3,0,0,0,8,0,false, 0xFFFFFFFF),
        S(0,2,0,0,0,0,1,1,false, 0,2,0,0,0,0,1,1,false, 0xFFFFFFFF),
    ];
    CmbStage[] cmb23 = [
        S(7,8,4,0,0,0,8,0,false, 7,8,4,0,0,0,8,0,false, 0xFFFFFFFF),
        S(0,2,0,0,0,0,1,1,false, 0,2,0,0,0,0,1,1,false, 0xFFFFFFFF),
    ];
    CmbStage[] cmb24 = [
        S(8,3,3,0,0,0,2,0,false, 3,3,3,0,0,0,0,0,false, 0xFFFFFFFF),
        S(7,1,0,2,0,0,9,0,false, 0,0,0,0,0,0,0,0,false, 0xFFFFFFFF),
    ];
    CmbStage[] cmb25 = [
        S(3,8,1,0,0,0,1,0,false, 3,8,1,0,0,0,1,0,false, 0xFFFFFFFF),
        S(0,2,0,0,0,0,1,1,false, 0,2,0,0,0,0,1,1,false, 0xFFFFFFFF),
    ];

    return new Dictionary<uint, (string, CmbStage[])> {
        { 0x087914CCu, ("#FIX_IMG_MDS", cmb10) },
        { 0x0B6A83F4u, ("#FIX_TON", cmb25) },
        { 0x1567A3ECu, ("#FIX_MDL", cmb17) },
        { 0x1862FC51u, ("#FIX_MDL_LGT", cmb12) },
        { 0x223BC1E5u, ("#FIX_CPT", cmb09) },
        { 0x24DC7F35u, ("#ANM_IMG", cmb10) },
        { 0x29941E1Au, ("#RST_SCRL", cmb10) },
        { 0x2D2F398Du, ("#FIX_CLR", cmb01) },
        { 0x30EE8488u, ("#FIX_MDS_FRG1_ONLY", cmb07) },
        { 0x3628D925u, ("#LYT_IMG", cmb10) },
        { 0x368E6811u, ("#FIX_MDS_IMG1", cmb11) },
        { 0x4096037Au, ("#FIX_TON_12_MDL_IMG1", cmb23) },
        { 0x41895887u, ("#FIX_MDS_IMG0", cmb10) },
        { 0x4F05D6BAu, ("#FIX_LIN", cmb01) },
        { 0x50F36F42u, ("#FIX_TON_12_MDL", cmb22) },
        { 0x53BC289Cu, ("#FIX_LIN_IMG0", cmb10) },
        { 0x547E69F1u, ("#FIX_IMG", cmb10) },
        { 0x5D8D2F49u, ("#ANM_CLR", cmb01) },
        { 0x61E3A1E6u, ("#FIX_MDL_SHR", cmb13) },
        { 0x72ADC94Cu, ("#FIX_FRM", cmb09) },
        { 0x7BF8A1AAu, ("#FIX_TON_12_MDS_SSS", cmb24) },
        { 0x8C0452ADu, ("#FIX_TON_12_SIL_MDL", cmb22) },
        { 0x986FAE19u, ("#FIX_MDS", cmb17) },
        { 0x992F7E64u, ("#FIX_TON_12", cmb22) },
        { 0x9E2DCFB3u, ("#FIX_MRG", cmb17) },
        { 0xAEFDD8F2u, ("#FIX_SEPIA", cmb20) },
        { 0xB216B334u, ("#FIX_TON_12_MDS_IMG1", cmb23) },
        { 0xB65968D9u, ("#POP_IMG", cmb10) },
        { 0xB67AF626u, ("#FIX_MDS_FRG2_ONLY", cmb08) },
        { 0xC00828FAu, ("#FIX_MRG_POS_IMG0", cmb10) },
        { 0xC0A58CCFu, ("#FIX_ALP", cmb00) },
        { 0xC3A0274Du, ("#FIX_TON_MDL", cmb25) },
        { 0xC3EB0994u, ("#FIX_MDS_PRIM_ONLY", cmb01) },
        { 0xCE883965u, ("#FIX_RGB", cmb19) },
        { 0xCF0838A5u, ("#POP_CLR", cmb01) },
        { 0xDDC0B1FEu, ("#FIX_MRG_IMG0", cmb10) },
        { 0xE99AD5B2u, ("#FIX_SKY", cmb01) },
        { 0xF0B13CD1u, ("#FIX_FNT", cmb05) },
        { 0xF3E59F75u, ("#FIX_TON_12_SIL", cmb22) },
        { 0xF9BC6979u, ("#FIX_MRG_POS", cmb17) },
        { 0xFC7B7F67u, ("#LYT_MRG", cmb10) },
    };
  }
}

