using System.IO;
using fin.io;
using level5.decompression;
using schema.binary;
using schema.binary.attributes;

namespace level5.schema;

/// <summary>
///   Level-5 3DS PICA200 TEV combiner configuration (<c>.cmb</c> / <c>CMBC00</c>).
///   Decoded and uploaded to PICA200 TEXENV registers at ExeFS VA 0x0022BFB0 (file 0x13BFB0),
///   using lookup tables at ExeFS VA 0x001FA7A4..0x001FA844 / 0x0033E024..0x0033E052.
/// </summary>
public sealed partial class Cmb {
  public CmbStage[] Stages { get; }

  public Cmb(IReadOnlyStandaloneFile file) : this(file.ReadAllBytes()) {}

  public Cmb(byte[] rawData) {
    using var er = new SchemaBinaryReader(new MemoryStream(rawData),
                                          Endianness.LittleEndian);
    var header = er.ReadNew<CmbHeader_>();
    var dataOffset = header.DataOffset;
    var stageCount = header.StageCount;

    var compressed = rawData.AsSpan(dataOffset).ToArray();
    var decompressed = new Level5Decompressor().Decompress(compressed);

    this.Stages = new CmbStage[stageCount];
    for (var i = 0; i < stageCount; i++) {
      var o = i * 0x20;
      this.Stages[i] = new CmbStage(
          RgbSources: [
              (CmbSource) decompressed[o + 0],
              (CmbSource) decompressed[o + 1],
              (CmbSource) decompressed[o + 2],
          ],
          RgbOperands: [
              (CmbRgbOperand) decompressed[o + 3],
              (CmbRgbOperand) decompressed[o + 4],
              (CmbRgbOperand) decompressed[o + 5],
          ],
          RgbOp: (CmbCombineOp) decompressed[o + 6],
          RgbScale: (byte) (1 << decompressed[o + 7]),
          RgbBufferUpdate: decompressed[o + 8] != 0,
          AlphaSources: [
              (CmbSource) decompressed[o + 12],
              (CmbSource) decompressed[o + 13],
              (CmbSource) decompressed[o + 14],
          ],
          AlphaOperands: [
              (CmbAlphaOperand) decompressed[o + 15],
              (CmbAlphaOperand) decompressed[o + 16],
              (CmbAlphaOperand) decompressed[o + 17],
          ],
          AlphaOp: (CmbCombineOp) decompressed[o + 18],
          AlphaScale: (byte) (1 << decompressed[o + 19]),
          AlphaBufferUpdate: decompressed[o + 20] != 0,
          ConstRgba: BitConverter.ToUInt32(decompressed, o + 24));
    }
  }

  [BinarySchema]
  private sealed partial class CmbHeader_ : IBinaryDeserializable {
    [Magic("CMBC00")]
    [SkipToPosition(8)]
    public ushort DataOffset { get; private set; }

    public ushort StageCount { get; private set; }
  }
}

public sealed record CmbStage(
    CmbSource[] RgbSources,
    CmbRgbOperand[] RgbOperands,
    CmbCombineOp RgbOp,
    byte RgbScale,
    bool RgbBufferUpdate,
    CmbSource[] AlphaSources,
    CmbAlphaOperand[] AlphaOperands,
    CmbCombineOp AlphaOp,
    byte AlphaScale,
    bool AlphaBufferUpdate,
    uint ConstRgba);

public enum CmbSource : byte {
  Previous = 0,
  Constant = 1,
  PrimaryColor = 2,
  Texture0 = 3,
  Texture1 = 4,
  Texture2 = 5,
  Texture3 = 6,
  FragmentPrimaryColor = 7,
  FragmentSecondaryColor = 8,
  PreviousBuffer = 9,
}

public enum CmbRgbOperand : byte {
  Color = 0,
  OneMinusColor = 1,
  Alpha = 2,
  OneMinusAlpha = 3,
  Red = 4,
  OneMinusRed = 5,
  Green = 6,
  OneMinusGreen = 7,
  Blue = 8,
  OneMinusBlue = 9,
}

public enum CmbAlphaOperand : byte {
  Alpha = 0,
  OneMinusAlpha = 1,
  Red = 2,
  OneMinusRed = 3,
  Green = 4,
  OneMinusGreen = 5,
  Blue = 6,
  OneMinusBlue = 7,
}

public enum CmbCombineOp : byte {
  Replace = 0,
  Modulate = 1,
  Add = 2,
  Subtract = 3,
  AddSigned = 4,
  Dot3Rgb = 5,
  Dot3Rgba = 6,
  Interpolate = 7,
  AddMultiply = 8,
  MultiplyAdd = 9,
}
