using schema.binary;
using schema.binary.attributes;

namespace dk64.schema.map;

/// <summary>
///   Shamelessly stolen from:
///   https://github.com/magcius/noclip.website/blob/main/src/DonkeyKong64/scenes.ts#L587
/// </summary>
[BinarySchema]
[PositionScope]
public sealed partial class Map : IBinaryDeserializable {
  [PadStart(0x34)]
  public uint DlStart { get; set; }

  public uint DlEnd { get; set; }

  [Ignore]
  public uint VertStart => this.DlEnd;

  [PadStart(4)]
  public uint VertEnd { get; set; }

  [PadStart(0x14)]
  private uint sectionStart_;

  [PadStart(4)]
  private uint sectionEnd_;

  private uint chunkCountOffset_;
  private uint chunkStart_;

  [RAtPosition(nameof(chunkCountOffset_))]
  private int chunkCount_;

  [RAtPosition(nameof(chunkStart_))]
  [RSequenceLength(nameof(chunkCount_))]
  public MapChunk[] MapChunks { get; set; }

  [Ignore]
  private uint SectionDataStart_ => this.sectionStart_ + 4;

  [Ignore]
  private int SectionDataSize_
    => (int) Math.Max(0, (long) this.sectionEnd_ - this.SectionDataStart_);

  [RAtPosition(nameof(SectionDataStart_))]
  [RScopedSize(nameof(SectionDataSize_))]
  [RUntilEof]
  public MapSection[] MapSections { get; set; }
}