using schema.binary;
using schema.binary.attributes;

namespace sysdolphin.schema.animation;

/// <summary>
///   Shamelessly stolen from:
///   https://github.com/Ploaj/HSDLib/blob/93a906444f34951c6eed4d8c6172bba43d4ada98/HSDRaw/Common/Animation/HSD_FigaTree.cs#L14
/// </summary>
[BinarySchema]
public sealed partial class FigaTree : IDatNode, IBinaryDeserializable {
  public int Type { get; set; }
  public int Unknown1 { get; set; }
  public float FrameCount { get; set; }
  public int TrackCountsOffset { get; set; }
  public int TrackDataOffset { get; set; }


  [RAtPointer(nameof(TrackCountsOffset))]
  [UntilSentinel(byte.MaxValue)]
  private List<byte> trackCounts_ = [];

  [RAtPointer(nameof(TrackDataOffset))]
  [InnerRElementCount(nameof(trackCounts_))]
  public List<List<FigaTreeTrack>> TrackNodes { get; } = [];
}