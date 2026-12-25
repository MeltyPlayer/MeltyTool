using fin.io;

using sm64.schema;

namespace sm64.memory;

public sealed class ExtractedSm64SegmentSource : ISm64SegmentSource {
  private readonly Dictionary<(byte segment, uint romStart, uint romEnd), IReadOnlyTreeFile>
      exactLookup_ = new();

  private readonly Dictionary<uint, IReadOnlyTreeFile>
      startOffsetLookup_ = new();

  private readonly Dictionary<byte, IReadOnlyTreeFile>
      segmentFallbackLookup_ = new();

  public ExtractedSm64SegmentSource(
      IReadOnlyTreeDirectory extractedRoot,
      IEnumerable<Sm64SegmentChunkRef> chunks) {
    foreach (var chunk in chunks) {
      var file = ResolveChunkFile(extractedRoot, chunk.FilePath);
      this.exactLookup_[(chunk.Segment, chunk.RomStart, chunk.RomEnd)] = file;
      this.startOffsetLookup_[chunk.RomStart] = file;
      this.segmentFallbackLookup_[chunk.Segment] = file;
    }
  }

  public bool TryLoadSegment(
      byte segment,
      uint romStart,
      uint romEnd,
      bool isCompressed,
      out Sm64SegmentData segmentData) {
    if (!this.exactLookup_.TryGetValue((segment, romStart, romEnd), out var file) &&
        !this.startOffsetLookup_.TryGetValue(romStart, out file) &&
        !this.segmentFallbackLookup_.TryGetValue(segment, out file)) {
      segmentData = new Sm64SegmentData([]);
      return false;
    }

    var bytes = file.ReadAllBytes();
    segmentData = new Sm64SegmentData(
        bytes,
        isCompressed ? 0u : romStart,
        isCompressed);
    return true;
  }

  public void LoadAllKnownSegments(ISm64Memory memory, IEnumerable<Sm64SegmentChunkRef> chunks) {
    foreach (var chunk in chunks) {
      this.TryLoadSegment(
          chunk.Segment,
          chunk.RomStart,
          chunk.RomEnd,
          chunk.IsCompressed,
          out var segData);
      if (segData.Data.Length > 0) {
        memory.SetSegmentData(
            chunk.Segment,
            segData.Data,
            null,
            segData.SegStart,
            segData.IsMio0);
      }
    }
  }

  public static IReadOnlyTreeFile ResolveChunkFile(
      IReadOnlyTreeDirectory extractedRoot,
      string relativePath) {
    var normalized = relativePath.Replace('\\', '/');
    return extractedRoot.AssertGetExistingFile(normalized);
  }
}

