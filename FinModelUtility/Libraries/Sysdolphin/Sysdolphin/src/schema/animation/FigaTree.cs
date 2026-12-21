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
  public List<byte> TrackCounts { get; set; } = [];

  [Ignore]
  public LinkedList<LinkedList<FigaTreeTrack>> TrackNodes { get; } = [];


  [RLogic]
  private void ReadTracks_(IBinaryReader br) {
      this.TrackNodes.Clear();

      br.ScopedReadAt(
          this.TrackDataOffset,
          () => {
            foreach (var trackCount in this.TrackCounts) {
              var treeTracks = new LinkedList<FigaTreeTrack>();
              for (var i = 0; i < trackCount; i++) {
                treeTracks.AddLast(br.ReadNew<FigaTreeTrack>());
              }

              this.TrackNodes.AddLast(treeTracks);
            }
          });
    }
}