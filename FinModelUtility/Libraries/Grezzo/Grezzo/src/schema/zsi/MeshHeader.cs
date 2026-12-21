using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.zsi;

[BinarySchema]
[WEmitDeferredAtEnd("zsiCmb")]
public sealed partial class MeshHeader : IBinaryConvertible {
  public byte Type { get; set; }

  [WElementCountOf(nameof(MeshEntries))]
  public byte EntryCount { get; private set; }

  public short Unk { get; set; }

  [WPointerTo(nameof(MeshEntries))]
  public uint EntryOffset { get; set; }

  [WPointerTo(nameof(unkData_), BaseDeferred = "zsiCmb")]
  public uint UnkOffset { get; set; }

  [RAtPointer(nameof(EntryOffset))]
  [RElementCount(nameof(EntryCount))]
  public MeshEntry[] MeshEntries { get; set; } = [];

  [RAtPointer(nameof(UnkOffset))]
  [WDeferTo("zsiCmb")]
  private MeshUnkData_ unkData_ = new();

  [Ignore]
  public ushort UnkValue {
    get => this.unkData_.Value;
    set => this.unkData_.Value = value;
  }

  [BinarySchema]
  private sealed partial class MeshUnkData_ : IBinaryConvertible {
    [PadStart(16)]
    public ushort Value { get; set; }
  }
}