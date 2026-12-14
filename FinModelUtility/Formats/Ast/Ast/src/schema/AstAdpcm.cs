using fin.math;

using schema.binary;
using schema.binary.attributes;

namespace ast.schema;

[BinarySchema]
public sealed partial class AstAdpcmBlock : IBinaryConvertible {
  public BlckHeader Header { get; } = new();

  [Ignore]
  private uint BlockSize_ => this.Header.BlockSizeInBytes;

  [RElementCount(nameof(BlockSize_))]
  public byte[] LeftChannelAdpcm { get; private set; } = [];

  [RElementCount(nameof(BlockSize_))]
  public byte[] RightChannelAdpcm { get; private set; } = [];
}

/// <summary>
///   Cobbled together from various sources:
///     - https://github.com/vgmstream/vgmstream/blob/37cc12295c92ec6aa874118fb237bd3821970836/src/meta/ast.c
/// </summary>
[BinarySchema]
public sealed partial class AstAdpcmBody : IAstBody {
  public Ast Parent { get; set; } = null!;

  [RUntilEof]
  public AstAdpcmBlock[] Blocks { get; private set; } = [];

  public IReadOnlyList<short>[] DecodeChannelData() {
    var sampleCount = this.Parent.StrmHeader.SampleCount;

    var leftChannel = new short[sampleCount];
    var leftChannelSampleIndex = 0;

    var rightChannel = new short[sampleCount];
    var rightChannelSampleIndex = 0;

    var histL1 = 0;
    var histL2 = 0;
    var histR1 = 0;
    var histR2 = 0;

    foreach (var block in this.Blocks) {
      decode_ngc_afc(block.LeftChannelAdpcm,
                     leftChannel,
                     sampleCount,
                     ref leftChannelSampleIndex,
                     ref histL1,
                     ref histL2);
      decode_ngc_afc(block.RightChannelAdpcm,
                     rightChannel,
                     sampleCount,
                     ref rightChannelSampleIndex,
                     ref histR1,
                     ref histR2);
    }

    return [leftChannel, rightChannel];
  }

  private static (short, short)[] afc_coefs = [
      (0, 0),
      (2048, 0),
      (0, 2048),
      (1024, 1024),
      (4096, -2048),
      (3584, -1536),
      (3072, -1024),
      (4608, -2560),
      (4200, -2248),
      (4800, -2300),
      (5120, -3072),
      (2048, -2048),
      (1024, -1024),
      (-1024, 1024),
      (-1024, 0),
      (-2048, 0)
  ];

  private static void decode_ngc_afc(ReadOnlySpan<byte> adpcmData,
                              Span<short> channelData,
                              uint sampleCount,
                              ref int sampleIndex,
                              ref int hist1,
                              ref int hist2) {
    var bytesPerFrame = 0x09;
    var samplesPerFrame = 16; // (bytesPerFrame - 1) * 2

    var frameCount = Math.Min(adpcmData.Length / bytesPerFrame,
                              sampleCount / samplesPerFrame);

    for (var frameIndex = 0; frameIndex < frameCount; ++frameIndex) {
      /* parse frame header */
      var frameOffset = frameIndex * bytesPerFrame;
      var frame = adpcmData.Slice(frameOffset, bytesPerFrame);

      var scale = 1 << ((frame[0] >> 4) & 0xf);
      var index = (frame[0] & 0xf);
      var coef1 = afc_coefs[index].Item1;
      var coef2 = afc_coefs[index].Item2;

      /* decode nibbles */
      for (var sI = 0; sI < samplesPerFrame; sI++, sampleIndex++) {
        if (sampleIndex >= sampleCount) {
          return;
        }
        var nibbles = frame[0x01 + sI / 2];

        var isLeftChannel = sampleIndex.GetBit(0);
        int sample = isLeftChannel
            ? /* high nibble first */
            GcAdpcmMath.GetLowNibbleSigned(nibbles)
            : GcAdpcmMath.GetHighNibbleSigned(nibbles);
        sample = ((sample * scale) << 11);
        sample = (sample + coef1 * hist1 + coef2 * hist2) >> 11;

        channelData[sampleIndex] = Clamp.Int16(sample);

        hist2 = hist1;
        hist1 = sample;
      }
    }
  }
}