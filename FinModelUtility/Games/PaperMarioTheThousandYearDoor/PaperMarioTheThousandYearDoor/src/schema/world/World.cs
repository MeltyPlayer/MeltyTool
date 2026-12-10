using schema.binary;
using schema.binary.attributes;

using ttyd.schema.world.chunks;

namespace ttyd.schema.world;

[BinarySchema]
public sealed partial class World : IBinaryDeserializable {
  [WSizeOfStream]
  private uint fileSize_;

  private uint mainDataSize_;
  private uint pointerFixupTableCount_;
  
  public uint NamedChunkTableCount { get; private set; }

  [Ignore]
  public uint MainDataOffset => 0x20;

  [Ignore]
  public uint PointerFixupTableOffset
    => this.MainDataOffset + this.mainDataSize_;

  [Ignore]
  public uint NamedChunkTableOffset
    => this.PointerFixupTableOffset + 4 * this.pointerFixupTableCount_;

  [RAtPosition(nameof(NamedChunkTableOffset))]
  public NamedChunkTable NameChunkTable { get; } = new();
}