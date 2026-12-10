using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.zsi;

[BinarySchema]
public sealed partial class MeshHeader : IBinaryDeserializable {
  public byte Type { get; set; }
  public byte EntryCount { get; private set; }
  public short Unk { get; set; }

  public uint EntryOffset { get; set; }
  public uint UnkOffset { get; set; }

  [RAtPosition(nameof(EntryOffset))]
  [RSequenceLength(nameof(EntryCount))]
  public MeshEntry[] MeshEntries { get; set; }

  [RAtPosition(16, Base = nameof(UnkOffset))]
  public ushort UnkValue { get; set; }
}