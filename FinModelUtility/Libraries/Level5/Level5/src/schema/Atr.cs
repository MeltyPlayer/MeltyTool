using System;
using System.IO;
using fin.io;
using fin.schema;
using level5.decompression;
using schema.binary;
using schema.binary.attributes;

namespace level5.schema;

/// <summary>
///   Level-5 3DS PICA render, blend, depth, and stencil state (<c>.atr</c> / <c>ATRC01</c> or <c>ATRC00</c>).
///   Nullable properties represent <c>0xFF</c>/<c>0xFFFF</c>/<c>-1.0f</c> ("inherit default").
/// </summary>
public sealed partial class Atr {
  public ushort PayloadSize { get; }

  /// <summary>
  ///   Reserved halfword at +0x02 (overwritten with 0 prior to decompression at
  ///   ELF 0x00228a18, never read, and always 0 in PLvsPW .atr files).
  /// </summary>
  public ushort Reserved02 { get; }

  public AtrColorWriteMask? ColorWriteMask { get; }
  public bool? DepthWriteEnabled { get; }
  public bool? StencilWriteEnabled { get; }

  /// <summary>
  ///   Defaults to 0 (ELF 0x00307eec), packs into internal +0x02 bits 0..1, but
  ///   is always unset (0xFF) in PLvsPW .atr files and unread by PICA emitter
  ///   0x00300d64.
  /// </summary>
  [Unknown]
  public byte? Unknown08 { get; }

  public bool? BlendEnabled { get; }
  public bool? AlphaTestEnabled { get; }
  public bool? DepthTestEnabled { get; }

  /// <summary>
  ///   Depth-group enable flag defaulting to false (ELF 0x00307ef8); when unset
  ///   and <see cref="Unknown20"/> &gt;= 0, ELF 0x00229098 sets it to
  ///   <c>Unknown20 != 0.0f</c>. Always 0xFF in PLvsPW .atr files and unread by
  ///   PICA emitter 0x00300d64.
  /// </summary>
  [Unknown]
  public bool? Unknown0C { get; }

  public bool? StencilTestEnabled { get; }

  /// <summary>
  ///   Defaults to 1 (ELF 0x00307f20), packs into internal +0x03 bits 4..5
  ///   beside <see cref="CullingEnabled"/>, always 0xFF in PLvsPW .atr files,
  ///   and unread by PICA emitter 0x00300d64.
  /// </summary>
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

  /// <summary>
  ///   Depth-group float parameter defaulting to 0.0f (ELF 0x00307efc) and
  ///   coupled with <see cref="Unknown0C"/> at ELF 0x00229098 (also present in
  ///   ATRC00 between <see cref="DepthTestFunction"/> and
  ///   <see cref="AlphaTestFunction"/>). Always null in PLvsPW .atr files and
  ///   unread by PICA emitter 0x00300d64.
  /// </summary>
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
    var header = er.ReadNew<AtrFile_>();
    var magic = header.Magic;
    var decompressed = header.DecompressedPayload;

    using var pr = new SchemaBinaryReader(new MemoryStream(decompressed),
                                          Endianness.LittleEndian);
    switch (magic) {
      case "ATRC01": {
        var body = pr.ReadNew<AtrC01Body_>();
        this.PayloadSize = body.PayloadSize;
        this.Reserved02 = body.Reserved02;
        this.ColorWriteMask = body.ColorWriteMask;
        this.DepthWriteEnabled = body.DepthWriteEnabled;
        this.StencilWriteEnabled = body.StencilWriteEnabled;
        this.Unknown08 = body.Unknown08;
        this.BlendEnabled = body.BlendEnabled;
        this.AlphaTestEnabled = body.AlphaTestEnabled;
        this.DepthTestEnabled = body.DepthTestEnabled;
        this.Unknown0C = body.Unknown0C;
        this.StencilTestEnabled = body.StencilTestEnabled;
        this.Unknown0E = body.Unknown0E;
        this.CullingEnabled = body.CullingEnabled;
        this.LogicOp = body.LogicOp;
        this.BlendEquationRgb = body.BlendEquationRgb;
        this.BlendSrcRgb = body.BlendSrcRgb;
        this.BlendDstRgb = body.BlendDstRgb;
        this.BlendEquationAlpha = body.BlendEquationAlpha;
        this.BlendSrcAlpha = body.BlendSrcAlpha;
        this.BlendDstAlpha = body.BlendDstAlpha;
        this.Unknown20 = body.Unknown20;
        this.AlphaTestReference = body.AlphaTestReference;
        this.AlphaTestFunction = body.AlphaTestFunction;
        this.DepthTestFunction = body.DepthTestFunction;
        this.StencilTestFunction = body.StencilTestFunction;
        this.StencilFailOp = body.StencilFailOp;
        this.StencilDepthFailOp = body.StencilDepthFailOp;
        this.StencilDepthPassOp = body.StencilDepthPassOp;
        this.StencilReference = body.StencilReference;
        this.StencilMask = body.StencilMask;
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

  [BinarySchema]
  private sealed partial class AtrFile_ : IBinaryDeserializable {
    [CharCount(6)]
    public string Magic { get; private set; } = "";

    [SkipToPosition(8)]
    private ushort dataOffset_;

    [RAtPointer(nameof(dataOffset_))]
    [StreamTransform<Level5DecompressTransform>]
    [RUntilEof]
    public byte[] DecompressedPayload { get; private set; } = [];
  }

  [BinarySchema]
  private sealed partial class AtrC01Body_ : IBinaryDeserializable {
    public ushort PayloadSize { get; private set; }
    public ushort Reserved02 { get; private set; }

    [IntegerFormat(IntegerType.Byte)]
    [NullIf((byte) 0xFF)]
    public AtrColorWriteMask? ColorWriteMask { get; private set; }

    [IntegerFormat(IntegerType.Byte)]
    [NullIf((byte) 0xFF)]
    public bool? DepthWriteEnabled { get; private set; }

    [IntegerFormat(IntegerType.Byte)]
    [NullIf((byte) 0xFF)]
    public bool? StencilWriteEnabled { get; private set; }

    private byte padding07_;

    [NullIf((byte) 0xFF)]
    public byte? Unknown08 { get; private set; }

    [IntegerFormat(IntegerType.Byte)]
    [NullIf((byte) 0xFF)]
    public bool? BlendEnabled { get; private set; }

    [IntegerFormat(IntegerType.Byte)]
    [NullIf((byte) 0xFF)]
    public bool? AlphaTestEnabled { get; private set; }

    [IntegerFormat(IntegerType.Byte)]
    [NullIf((byte) 0xFF)]
    public bool? DepthTestEnabled { get; private set; }

    [IntegerFormat(IntegerType.Byte)]
    [NullIf((byte) 0xFF)]
    public bool? Unknown0C { get; private set; }

    [IntegerFormat(IntegerType.Byte)]
    [NullIf((byte) 0xFF)]
    public bool? StencilTestEnabled { get; private set; }

    [NullIf((byte) 0xFF)]
    public byte? Unknown0E { get; private set; }

    [IntegerFormat(IntegerType.Byte)]
    [NullIf((byte) 0xFF)]
    public bool? CullingEnabled { get; private set; }

    [SkipToPosition(0x14)]
    [IntegerFormat(IntegerType.Byte)]
    [NullIf((byte) 0xFF)]
    public AtrLogicOp? LogicOp { get; private set; }

    [SkipToPosition(0x18)]
    [IntegerFormat(IntegerType.Byte)]
    [NullIf((byte) 0xFF)]
    public AtrBlendEquation? BlendEquationRgb { get; private set; }

    [IntegerFormat(IntegerType.Byte)]
    [NullIf((byte) 0xFF)]
    public AtrBlendFactor? BlendSrcRgb { get; private set; }

    [IntegerFormat(IntegerType.Byte)]
    [NullIf((byte) 0xFF)]
    public AtrBlendFactor? BlendDstRgb { get; private set; }

    [IntegerFormat(IntegerType.Byte)]
    [NullIf((byte) 0xFF)]
    public AtrBlendEquation? BlendEquationAlpha { get; private set; }

    [IntegerFormat(IntegerType.Byte)]
    [NullIf((byte) 0xFF)]
    public AtrBlendFactor? BlendSrcAlpha { get; private set; }

    [IntegerFormat(IntegerType.Byte)]
    [NullIf((byte) 0xFF)]
    public AtrBlendFactor? BlendDstAlpha { get; private set; }

    [SkipToPosition(0x20)]
    [NullIf(IfCompare.Less, 0f, Sentinel = -1f)]
    public float? Unknown20 { get; private set; }

    [NullIf(IfCompare.Less, 0f, Sentinel = -1f)]
    public float? AlphaTestReference { get; private set; }

    [IntegerFormat(IntegerType.Byte)]
    [NullIf((byte) 0xFF)]
    public AtrCompareFunction? AlphaTestFunction { get; private set; }

    [SkipToPosition(0x2C)]
    [IntegerFormat(IntegerType.Byte)]
    [NullIf((byte) 0xFF)]
    public AtrCompareFunction? DepthTestFunction { get; private set; }

    [SkipToPosition(0x30)]
    [IntegerFormat(IntegerType.Byte)]
    [NullIf((byte) 0xFF)]
    public AtrCompareFunction? StencilTestFunction { get; private set; }

    [IntegerFormat(IntegerType.Byte)]
    [NullIf((byte) 0xFF)]
    public AtrStencilOp? StencilFailOp { get; private set; }

    [IntegerFormat(IntegerType.Byte)]
    [NullIf((byte) 0xFF)]
    public AtrStencilOp? StencilDepthFailOp { get; private set; }

    [IntegerFormat(IntegerType.Byte)]
    [NullIf((byte) 0xFF)]
    public AtrStencilOp? StencilDepthPassOp { get; private set; }

    [NullIf((ushort) 0xFFFF)]
    public ushort? StencilReference { get; private set; }

    [NullIf((ushort) 0xFFFF)]
    public ushort? StencilMask { get; private set; }
  }

  private static bool? ReadOptionalIntBool(IBinaryReader r) {
    var v = r.ReadInt32();
    return v < 0 ? null : v != 0;
  }

  private static float? ReadOptionalFloat(IBinaryReader r) {
    var v = r.ReadSingle();
    return v < 0f ? null : v;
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
