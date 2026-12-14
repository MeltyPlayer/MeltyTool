using schema.binary;
using schema.binary.attributes;

namespace ast.schema;

[BinarySchema]
public sealed partial class AstPcm16Body : IAstBody {
  public Ast Parent { get; set; } = null!;

  [Ignore]
  private short[][] channelData_ = [];

  [RLogic]
  private void ReadPcm16_(IBinaryReader br) {
    var channelCount = 2;
    var sampleCount = this.Parent.StrmHeader.SampleCount;

    var channelData = new short[channelCount][];
    for (var i = 0; i < channelCount; ++i) {
      channelData[i] = new short[sampleCount];
    }
    this.channelData_ = channelData;

    for (var i = 0; i < channelCount; i += 2) {
      for (var currentSample = 0; currentSample < sampleCount;) {
        if (br.Eof) {
          break;
        }

        var blckHeader = br.ReadNew<BlckHeader>();

        var blockSizeInBytes = blckHeader.BlockSizeInBytes;
        var blockSizeInShorts = blockSizeInBytes / 2;

        for (var chan = 0; chan < channelCount; chan++) {
          if (chan / 2 == i / 2) {
            var shorts =
                br.ReadInt16s(Math.Min(blockSizeInShorts,
                                       (br.Length - br.Position) / 2));

            if (shorts.Length != blockSizeInShorts) {
              if (currentSample + blockSizeInBytes / 2 >= sampleCount &&
                  chan + 1 == channelCount) {
                /* it seems that the last block is cut off? */
              }
            }

            for (var s = 0; s < shorts.Length; ++s) {
              if (currentSample + s < sampleCount) {
                channelData[chan][currentSample + s] = shorts[s];
              }
            }
          } else {
            // Skips samples
            br.Position += blockSizeInBytes;
          }
        }

        currentSample += (int) blockSizeInShorts;
      }
    }
  }

  public IReadOnlyList<short>[] DecodeChannelData() => this.channelData_;
}