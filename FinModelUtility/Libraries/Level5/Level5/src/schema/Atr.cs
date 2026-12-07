using System;
using System.IO;
using fin.io;
using fin.schema;
using level5.decompression;
using schema.binary;

namespace level5.schema;

/// <summary>
///   Level-5 3DS PICA render, blend, depth, and stencil state (<c>.atr</c> / <c>ATRC01</c> or <c>ATRC00</c>).
///   Nullable properties represent <c>0xFF</c>/<c>0xFFFF</c>/<c>-1.0f</c> ("inherit default").
/// </summary>
public sealed class Atr {
  public ushort PayloadSize { get; }

  [Unknown]
  public ushort Unknown02 { get; }

  public AtrColorWriteMask? ColorWriteMask { get; }
  public bool? DepthWriteEnabled { get; }
  public bool? StencilWriteEnabled { get; }

  [Unknown]
  public byte? Unknown08 { get; }

  public bool? BlendEnabled { get; }
  public bool? AlphaTestEnabled { get; }
  public bool? DepthTestEnabled { get; }

  [Unknown]
  public bool? Unknown0C { get; }

  public bool? StencilTestEnabled { get; }

  [Unknown]
  public byte? Unknown0E { get; }

  public bool? CullingEnabled { get; }
  public AtrLogicOp? LogicOp { get; }

  public AtrBlendEquation? BlendEquationRgb { get; }
  public AtrBlendFactor? BlendSrcRgb { get; }
  public AtrBlendFactor? BlendDstRgb { get; }
  public AtrBlendEquation? BlendEquationAlpha { get; }
  public AtrBlendFactor? BlendSrcAlpha { get; }
  public AtrBlendFactor? BlendDstAlpha { get; }

  [Unknown]
  public float? Unknown20 { get; }

  public float? AlphaTestReference { get; }
  public AtrCompareFunction? AlphaTestFunction { get; }
  public AtrCompareFunction? DepthTestFunction { get; }
  public AtrCompareFunction? StencilTestFunction { get; }
  public AtrStencilOp? StencilFailOp { get; }
  public AtrStencilOp? StencilDepthFailOp { get; }
  public AtrStencilOp? StencilDepthPassOp { get; }
  public ushort? StencilReference { get; }
  public ushort? StencilMask { get; }

  public Atr(IReadOnlyStandaloneFile file) : this(file.ReadAllBytes()) {}

  public Atr(byte[] rawData) {
    using var er = new SchemaBinaryReader(new MemoryStream(rawData),
                                          Endianness.LittleEndian);
    var magic = er.ReadString(6);
    er.Position = 8;
    var dataOffset = er.ReadUInt16();

    var compressed = rawData.AsSpan((int) dataOffset).ToArray();
    var decompressed = new Level5Decompressor().Decompress(compressed);

    using var pr = new SchemaBinaryReader(new MemoryStream(decompressed),
                                          Endianness.LittleEndian);
    switch (magic) {
      case "ATRC01": {
        this.PayloadSize = pr.ReadUInt16();
        this.Unknown02 = pr.ReadUInt16();

        var colorMask = pr.ReadByte();
        this.ColorWriteMask = colorMask == 0xFF
            ? null
            : (AtrColorWriteMask) colorMask;
        this.DepthWriteEnabled = ReadOptionalBool(pr);
        this.StencilWriteEnabled = ReadOptionalBool(pr);
        pr.ReadByte(); // 0x07 padding

        this.Unknown08 = ReadOptionalByte(pr);
        this.BlendEnabled = ReadOptionalBool(pr);
        this.AlphaTestEnabled = ReadOptionalBool(pr);
        this.DepthTestEnabled = ReadOptionalBool(pr);
        this.Unknown0C = ReadOptionalBool(pr);
        this.StencilTestEnabled = ReadOptionalBool(pr);
        this.Unknown0E = ReadOptionalByte(pr);
        this.CullingEnabled = ReadOptionalBool(pr);

        pr.Position = 0x14;
        this.LogicOp = ReadOptionalEnum<AtrLogicOp>(pr);

        pr.Position = 0x18;
        this.BlendEquationRgb = ReadOptionalEnum<AtrBlendEquation>(pr);
        this.BlendSrcRgb = ReadOptionalEnum<AtrBlendFactor>(pr);
        this.BlendDstRgb = ReadOptionalEnum<AtrBlendFactor>(pr);
        this.BlendEquationAlpha = ReadOptionalEnum<AtrBlendEquation>(pr);
        this.BlendSrcAlpha = ReadOptionalEnum<AtrBlendFactor>(pr);
        this.BlendDstAlpha = ReadOptionalEnum<AtrBlendFactor>(pr);

        pr.Position = 0x20;
        this.Unknown20 = ReadOptionalFloat(pr);
        this.AlphaTestReference = ReadOptionalFloat(pr);
        this.AlphaTestFunction = ReadOptionalEnum<AtrCompareFunction>(pr);

        pr.Position = 0x2C;
        this.DepthTestFunction = ReadOptionalEnum<AtrCompareFunction>(pr);

        pr.Position = 0x30;
        this.StencilTestFunction = ReadOptionalEnum<AtrCompareFunction>(pr);
        this.StencilFailOp = ReadOptionalEnum<AtrStencilOp>(pr);
        this.StencilDepthFailOp = ReadOptionalEnum<AtrStencilOp>(pr);
        this.StencilDepthPassOp = ReadOptionalEnum<AtrStencilOp>(pr);
        this.StencilReference = ReadOptionalUInt16(pr);
        this.StencilMask = ReadOptionalUInt16(pr);
        break;
      }
      case "ATRC00": {
        this.PayloadSize = (ushort) decompressed.Length;
        this.CullingEnabled = ReadOptionalIntBool(pr);
        this.DepthWriteEnabled = ReadOptionalIntBool(pr);
        this.DepthTestEnabled = ReadOptionalIntBool(pr);
        this.DepthTestFunction = MapGlCompareFunction(pr.ReadInt32());
        this.Unknown20 = ReadOptionalFloat(pr);
        this.AlphaTestFunction = MapGlCompareFunction(pr.ReadInt32());
        this.AlphaTestReference = ReadOptionalFloat(pr);
        this.BlendEquationRgb = MapGlBlendEquation(pr.ReadInt32());
        this.BlendSrcRgb = MapGlBlendFactor(pr.ReadInt32());
        this.BlendDstRgb = MapGlBlendFactor(pr.ReadInt32());
        this.BlendEquationAlpha = MapGlBlendEquation(pr.ReadInt32());
        this.BlendSrcAlpha = MapGlBlendFactor(pr.ReadInt32());
        this.BlendDstAlpha = MapGlBlendFactor(pr.ReadInt32());

        var r = pr.ReadInt32();
        var g = pr.ReadInt32();
        var b = pr.ReadInt32();
        var a = pr.ReadInt32();
        if (r >= 0 && g >= 0 && b >= 0 && a >= 0) {
          this.ColorWriteMask =
              (r == 1 ? AtrColorWriteMask.Red : 0) |
              (g == 1 ? AtrColorWriteMask.Green : 0) |
              (b == 1 ? AtrColorWriteMask.Blue : 0) |
              (a == 1 ? AtrColorWriteMask.Alpha : 0);
        }
        break;
      }
      default:
        throw new InvalidDataException($"Unsupported ATR magic: '{magic}'.");
    }
  }

  private static byte? ReadOptionalByte(IBinaryReader r) {
    var b = r.ReadByte();
    return b == 0xFF ? null : b;
  }

  private static bool? ReadOptionalBool(IBinaryReader r) {
    var b = r.ReadByte();
    return b == 0xFF ? null : b != 0;
  }

  private static bool? ReadOptionalIntBool(IBinaryReader r) {
    var v = r.ReadInt32();
    return v < 0 ? null : v != 0;
  }

  private static ushort? ReadOptionalUInt16(IBinaryReader r) {
    var v = r.ReadUInt16();
    return v == 0xFFFF ? null : v;
  }

  private static float? ReadOptionalFloat(IBinaryReader r) {
    var v = r.ReadSingle();
    return v < 0f ? null : v;
  }

  private static TEnum? ReadOptionalEnum<TEnum>(IBinaryReader r)
      where TEnum : struct, Enum {
    var b = r.ReadByte();
    return b == 0xFF ? null : (TEnum) Enum.ToObject(typeof(TEnum), b);
  }

  private static AtrCompareFunction? MapGlCompareFunction(int glValue) =>
      glValue switch {
          0x0200 => AtrCompareFunction.Never,
          0x0207 => AtrCompareFunction.Always,
          0x0202 => AtrCompareFunction.Equal,
          0x0205 => AtrCompareFunction.NotEqual,
          0x0201 => AtrCompareFunction.Less,
          0x0203 => AtrCompareFunction.LessOrEqual,
          0x0204 => AtrCompareFunction.Greater,
          0x0206 => AtrCompareFunction.GreaterOrEqual,
          _      => null,
      };

  private static AtrBlendEquation? MapGlBlendEquation(int glValue) =>
      glValue switch {
          0x8006 => AtrBlendEquation.Add,
          0x800A => AtrBlendEquation.Subtract,
          0x800B => AtrBlendEquation.ReverseSubtract,
          0x8007 => AtrBlendEquation.Min,
          0x8008 => AtrBlendEquation.Max,
          _      => null,
      };

  private static AtrBlendFactor? MapGlBlendFactor(int glValue) =>
      glValue switch {
          0x0000 => AtrBlendFactor.Zero,
          0x0001 => AtrBlendFactor.One,
          0x0306 => AtrBlendFactor.DstColor,
          0x0307 => AtrBlendFactor.OneMinusDstColor,
          0x0304 => AtrBlendFactor.DstAlpha,
          0x0305 => AtrBlendFactor.OneMinusDstAlpha,
          0x0300 => AtrBlendFactor.SrcColor,
          0x0301 => AtrBlendFactor.OneMinusSrcColor,
          0x0302 => AtrBlendFactor.SrcAlpha,
          0x0303 => AtrBlendFactor.OneMinusSrcAlpha,
          0x0308 => AtrBlendFactor.SrcAlphaSaturate,
          0x8001 => AtrBlendFactor.ConstantColor,
          0x8002 => AtrBlendFactor.OneMinusConstantColor,
          0x8003 => AtrBlendFactor.ConstantAlpha,
          0x8004 => AtrBlendFactor.OneMinusConstantAlpha,
          _      => null,
      };
}

[Flags]
public enum AtrColorWriteMask : byte {
  Red = 1 << 0,
  Green = 1 << 1,
  Blue = 1 << 2,
  Alpha = 1 << 3,
}

public enum AtrCompareFunction : byte {
  Never = 0,
  Always = 1,
  Equal = 2,
  NotEqual = 3,
  Less = 4,
  LessOrEqual = 5,
  Greater = 6,
  GreaterOrEqual = 7,
}

public enum AtrBlendEquation : byte {
  Add = 0,
  Subtract = 1,
  ReverseSubtract = 2,
  Min = 3,
  Max = 4,
}

public enum AtrBlendFactor : byte {
  Zero = 0,
  One = 1,
  DstColor = 2,
  OneMinusDstColor = 3,
  DstAlpha = 4,
  OneMinusDstAlpha = 5,
  SrcColor = 6,
  OneMinusSrcColor = 7,
  SrcAlpha = 8,
  OneMinusSrcAlpha = 9,
  SrcAlphaSaturate = 10,
  ConstantColor = 11,
  OneMinusConstantColor = 12,
  ConstantAlpha = 13,
  OneMinusConstantAlpha = 14,
}

public enum AtrStencilOp : byte {
  Keep = 0,
  Zero = 1,
  Replace = 2,
  Increment = 3,
  Decrement = 4,
  Invert = 5,
  IncrementWrap = 6,
  DecrementWrap = 7,
}

public enum AtrLogicOp : byte {
  Clear = 0,
  Set = 1,
  Copy = 2,
  CopyInverted = 3,
  Noop = 4,
  Invert = 5,
  And = 6,
  Nand = 7,
  Or = 8,
  Nor = 9,
  Xor = 10,
  Equiv = 11,
  AndReverse = 12,
  AndInverted = 13,
  OrReverse = 14,
  OrInverted = 15,
}
