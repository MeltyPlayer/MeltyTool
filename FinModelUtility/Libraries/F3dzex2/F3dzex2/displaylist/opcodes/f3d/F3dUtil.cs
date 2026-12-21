using System;

using f3dzex2.combiner;
using f3dzex2.image;

using schema.binary;
using schema.binary.attributes;


namespace f3dzex2.displaylist.opcodes.f3d;

public static partial class F3dUtil {
  public static SetCombineOpcodeCommand ParseSetCombineOpcodeCommand(
      IBinaryReader br) {
    br.Position -= 1;
    var p = br.ReadNew<SetCombineRawPacket_>();

    return new SetCombineOpcodeCommand {
        CombinerCycleParams0 = new CombinerCycleParams {
            ColorMuxA = GetColorMuxA_(p.A),
            ColorMuxB = GetColorMuxB_(p.B),
            ColorMuxC = GetColorMuxC_(p.C),
            ColorMuxD = GetColorMuxD_(p.D),
            AlphaMuxA = GetAlphaMuxABD_(p.E),
            AlphaMuxB = GetAlphaMuxABD_(p.F),
            AlphaMuxC = GetAlphaMuxC_(p.G),
            AlphaMuxD = GetAlphaMuxABD_(p.H),
        },
        CombinerCycleParams1 = new CombinerCycleParams {
            ColorMuxA = GetColorMuxA_(p.I),
            ColorMuxB = GetColorMuxB_(p.J),
            ColorMuxC = GetColorMuxC_(p.K),
            ColorMuxD = GetColorMuxD_(p.L),
            AlphaMuxA = GetAlphaMuxABD_(p.M),
            AlphaMuxB = GetAlphaMuxABD_(p.N),
            AlphaMuxC = GetAlphaMuxC_(p.O),
            AlphaMuxD = GetAlphaMuxABD_(p.P),
        }
    };
  }

  /// <summary>
  ///   http://ultra64.ca/files/documentation/online-manuals/man/pro-man/pro12/index12.6.html#:~:text=Color%20Combiner%20(CC)%20can%20perform,in%20one%2Dcycle%20mode).
  /// </summary>
  private static GenericColorMux GetColorMuxA_(uint value) => value switch {
      0 => GenericColorMux.G_CCMUX_COMBINED,
      1 => GenericColorMux.G_CCMUX_TEXEL0,
      2 => GenericColorMux.G_CCMUX_TEXEL1,
      3 => GenericColorMux.G_CCMUX_PRIMITIVE,
      4 => GenericColorMux.G_CCMUX_SHADE,
      5 => GenericColorMux.G_CCMUX_ENVIRONMENT,
      6 => GenericColorMux.G_CCMUX_1,
      7 => GenericColorMux.G_CCMUX_NOISE,
      >= 8 and <= 15 => GenericColorMux.G_CCMUX_0,
      _ => throw new ArgumentOutOfRangeException(nameof(value), value, null)
  };

  private static GenericColorMux GetColorMuxB_(uint value) => value switch {
      0 => GenericColorMux.G_CCMUX_COMBINED,
      1 => GenericColorMux.G_CCMUX_TEXEL0,
      2 => GenericColorMux.G_CCMUX_TEXEL1,
      3 => GenericColorMux.G_CCMUX_PRIMITIVE,
      4 => GenericColorMux.G_CCMUX_SHADE,
      5 => GenericColorMux.G_CCMUX_ENVIRONMENT,
      6 => GenericColorMux.G_CCMUX_CENTER,
      7 => GenericColorMux.G_CCMUX_K4,
      >= 8 and <= 15 => GenericColorMux.G_CCMUX_0,
      _ => throw new ArgumentOutOfRangeException(nameof(value), value, null)
  };

  private static GenericColorMux GetColorMuxC_(uint value) => value switch {
      0 => GenericColorMux.G_CCMUX_COMBINED,
      1 => GenericColorMux.G_CCMUX_TEXEL0,
      2 => GenericColorMux.G_CCMUX_TEXEL1,
      3 => GenericColorMux.G_CCMUX_PRIMITIVE,
      4 => GenericColorMux.G_CCMUX_SHADE,
      5 => GenericColorMux.G_CCMUX_ENVIRONMENT,
      6 => GenericColorMux.G_CCMUX_SCALE,
      7 => GenericColorMux.G_CCMUX_COMBINED_ALPHA,
      8 => GenericColorMux.G_CCMUX_TEXEL0_ALPHA,
      9 => GenericColorMux.G_CCMUX_TEXEL1_ALPHA,
      10 => GenericColorMux.G_CCMUX_PRIMITIVE_ALPHA,
      11 => GenericColorMux.G_CCMUX_SHADE_ALPHA,
      12 => GenericColorMux.G_CCMUX_ENV_ALPHA,
      13 => GenericColorMux.G_CCMUX_LOD_FRAC,
      14 => GenericColorMux.G_CCMUX_PRIM_LOD_FRAC,
      15 => GenericColorMux.G_CCMUX_K5,
      >= 16 and <= 31 => GenericColorMux.G_CCMUX_0,
      _ => throw new ArgumentOutOfRangeException(nameof(value), value, null)
  };

  private static GenericColorMux GetColorMuxD_(uint value) => value switch {
      0 => GenericColorMux.G_CCMUX_COMBINED,
      1 => GenericColorMux.G_CCMUX_TEXEL0,
      2 => GenericColorMux.G_CCMUX_TEXEL1,
      3 => GenericColorMux.G_CCMUX_PRIMITIVE,
      4 => GenericColorMux.G_CCMUX_SHADE,
      5 => GenericColorMux.G_CCMUX_ENVIRONMENT,
      6 => GenericColorMux.G_CCMUX_1,
      7 => GenericColorMux.G_CCMUX_0,
      _ => throw new ArgumentOutOfRangeException(nameof(value), value, null)
  };

  private static GenericAlphaMux GetAlphaMuxABD_(uint value) => value switch {
      0 => GenericAlphaMux.G_ACMUX_COMBINED,
      1 => GenericAlphaMux.G_ACMUX_TEXEL0,
      2 => GenericAlphaMux.G_ACMUX_TEXEL1,
      3 => GenericAlphaMux.G_ACMUX_PRIMITIVE,
      4 => GenericAlphaMux.G_ACMUX_SHADE,
      5 => GenericAlphaMux.G_ACMUX_ENVIRONMENT,
      6 => GenericAlphaMux.G_ACMUX_1,
      7 => GenericAlphaMux.G_ACMUX_0,
      _ => throw new ArgumentOutOfRangeException(nameof(value), value, null)
  };

  private static GenericAlphaMux GetAlphaMuxC_(uint value) => value switch {
      0 => GenericAlphaMux.G_ACMUX_LOD_FRACTION,
      1 => GenericAlphaMux.G_ACMUX_TEXEL0,
      2 => GenericAlphaMux.G_ACMUX_TEXEL1,
      3 => GenericAlphaMux.G_ACMUX_PRIMITIVE,
      4 => GenericAlphaMux.G_ACMUX_SHADE,
      5 => GenericAlphaMux.G_ACMUX_ENVIRONMENT,
      6 => GenericAlphaMux.G_ACMUX_PRIM_LOD_FRAC,
      7 => GenericAlphaMux.G_ACMUX_0,
      _ => throw new ArgumentOutOfRangeException(nameof(value), value, null)
  };

  public static LoadBlockOpcodeCommand ParseLoadBlockOpcodeCommand(
      IBinaryReader br) {
    br.Position -= 1;
    var p = br.ReadNew<LoadBlockRawPacket_>();

    return new LoadBlockOpcodeCommand {
        TileDescriptorIndex = p.TileDescriptorIndex,
        Uls = p.Uls,
        Ult = p.Ult,
        Texels = p.Texels,
        Dxt = p.Dxt,
    };
  }

  public static SetTileOpcodeCommand ParseSetTileOpcodeCommand(
      IBinaryReader br) {
    br.Position -= 1;
    var p = br.ReadNew<SetTileRawPacket_>();

    return new SetTileOpcodeCommand {
        TileDescriptorIndex = p.TileDescriptorIndex,
        ColorFormat = (N64ColorFormat) p.ColorFormat,
        BitsPerTexel = (BitsPerTexel) p.BitsPerTexel,
        Palette = p.Palette,
        WrapModeS = p.WrapModeS,
        MaskS = p.MaskS,
        ShiftS = p.ShiftS,
        WrapModeT = p.WrapModeT,
        MaskT = p.MaskT,
        ShiftT = p.ShiftT,
        Num64BitValuesPerRow = p.Num64BitValuesPerRow,
        OffsetOfTextureInTmem = p.OffsetOfTextureInTmem,
    };
  }

  public static SetTileSizeOpcodeCommand ParseSetTileSizeOpcodeCommand(
      IBinaryReader br) {
    br.Position -= 1;
    var p = br.ReadNew<TileCoordsRawPacket_>();

    return new SetTileSizeOpcodeCommand {
        TileDescriptorIndex = p.TileDescriptorIndex,
        Uls = p.Uls,
        Ult = p.Ult,
        Lrs = p.Lrs,
        Lrt = p.Lrt,
    };
  }

  public static LoadTileOpcodeCommand ParseLoadTileOpcodeCommand(
      IBinaryReader br) {
    br.Position -= 1;
    var p = br.ReadNew<TileCoordsRawPacket_>();

    return new LoadTileOpcodeCommand {
        TileDescriptorIndex = p.TileDescriptorIndex,
        Uls = p.Uls,
        Ult = p.Ult,
        Lrs = p.Lrs,
        Lrt = p.Lrt,
    };
  }

  public static TextureOpcodeCommand ParseTextureOpcodeCommand(
      IBinaryReader br,
      bool shiftStateByOne) {
    br.AssertByte(0);
    var p = br.ReadNew<TextureTileBits_>();
    var stateByte = br.ReadByte();
    var newTileDescriptorState =
        (TileDescriptorState) (shiftStateByOne ? stateByte >> 1 : stateByte);
    var horizontalScale = br.ReadUInt16();
    var verticalScale = br.ReadUInt16();

    return new TextureOpcodeCommand {
        TileDescriptorIndex = p.TileDescriptorIndex,
        NewTileDescriptorState = newTileDescriptorState,
        HorizontalScaling = horizontalScale,
        VerticalScaling = verticalScale,
        MaximumNumberOfMipmapsMinus1 = p.MaximumNumberOfMipmapsMinus1,
    };
  }

  [BitFieldSchema<byte>(BitOrder.MsbFirst)]
  private partial struct TextureTileBits_ : IBinaryConvertible {
    [PadBits(2)]
    [Bits(3)]
    public partial byte MaximumNumberOfMipmapsMinus1 { get; set; }

    [Bits(3)]
    public partial TileDescriptorIndex TileDescriptorIndex { get; set; }
  }

  [BitFieldSchema<ulong>(BitOrder.MsbFirst)]
  private partial struct SetCombineRawPacket_ : IBinaryConvertible {
    [Bits(8)]
    public partial byte Opcode { get; set; }

    [Bits(4)]
    public partial byte A { get; set; }

    [Bits(5)]
    public partial byte C { get; set; }

    [Bits(3)]
    public partial byte E { get; set; }

    [Bits(3)]
    public partial byte G { get; set; }

    [Bits(4)]
    public partial byte I { get; set; }

    [Bits(5)]
    public partial byte K { get; set; }

    [Bits(4)]
    public partial byte B { get; set; }

    [Bits(4)]
    public partial byte J { get; set; }

    [Bits(3)]
    public partial byte M { get; set; }

    [Bits(3)]
    public partial byte O { get; set; }

    [Bits(3)]
    public partial byte D { get; set; }

    [Bits(3)]
    public partial byte F { get; set; }

    [Bits(3)]
    public partial byte H { get; set; }

    [Bits(3)]
    public partial byte L { get; set; }

    [Bits(3)]
    public partial byte N { get; set; }

    [Bits(3)]
    public partial byte P { get; set; }
  }

  [BitFieldSchema<ulong>(BitOrder.MsbFirst)]
  private partial struct LoadBlockRawPacket_ : IBinaryConvertible {
    [Bits(8)]
    public partial byte Opcode { get; set; }

    [Bits(12)]
    [FixedPoint(0, 10, 2)]
    public partial float Uls { get; set; }

    [Bits(12)]
    [FixedPoint(0, 10, 2)]
    public partial float Ult { get; set; }

    [PadBits(4)]
    [Bits(4)]
    public partial TileDescriptorIndex TileDescriptorIndex { get; set; }

    [Bits(12)]
    public partial ushort Texels { get; set; }

    [Bits(12)]
    public partial ushort Dxt { get; set; }
  }

  [BitFieldSchema<ulong>(BitOrder.MsbFirst)]
  private partial struct SetTileRawPacket_ : IBinaryConvertible {
    [Bits(8)]
    public partial byte Opcode { get; set; }

    [Bits(3)]
    public partial byte ColorFormat { get; set; }

    [Bits(2)]
    public partial byte BitsPerTexel { get; set; }

    [PadBits(1)]
    [Bits(9)]
    public partial ushort Num64BitValuesPerRow { get; set; }

    [Bits(9)]
    public partial ushort OffsetOfTextureInTmem { get; set; }

    [PadBits(5)]
    [Bits(3)]
    public partial TileDescriptorIndex TileDescriptorIndex { get; set; }

    [Bits(4)]
    public partial ushort Palette { get; set; }

    [Bits(2)]
    public partial F3dWrapMode WrapModeT { get; set; }

    [Bits(4)]
    public partial ushort MaskT { get; set; }

    [Bits(4)]
    public partial ushort ShiftT { get; set; }

    [Bits(2)]
    public partial F3dWrapMode WrapModeS { get; set; }

    [Bits(4)]
    public partial ushort MaskS { get; set; }

    [Bits(4)]
    public partial ushort ShiftS { get; set; }
  }

  [BitFieldSchema<ulong>(BitOrder.MsbFirst)]
  private partial struct TileCoordsRawPacket_ : IBinaryConvertible {
    [Bits(8)]
    public partial byte Opcode { get; set; }

    [Bits(12)]
    [FixedPoint(0, 10, 2)]
    public partial float Uls { get; set; }

    [Bits(12)]
    [FixedPoint(0, 10, 2)]
    public partial float Ult { get; set; }

    [PadBits(4)]
    [Bits(4)]
    public partial TileDescriptorIndex TileDescriptorIndex { get; set; }

    [Bits(12)]
    [FixedPoint(0, 10, 2)]
    public partial float Lrs { get; set; }

    [Bits(12)]
    [FixedPoint(0, 10, 2)]
    public partial float Lrt { get; set; }
  }
}