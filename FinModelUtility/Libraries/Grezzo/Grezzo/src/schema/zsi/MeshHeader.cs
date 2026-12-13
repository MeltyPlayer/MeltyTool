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

  [Ignore]
  public uint UnkOffset { get; set; }

  [RAtPointer(nameof(EntryOffset))]
  [RElementCount(nameof(EntryCount))]
  public MeshEntry[] MeshEntries { get; set; } = [];

  [Ignore]
  public ushort UnkValue { get; set; }

  [Ignore]
  private WriterLabel unkLabel_;

  [RLogic]
  private void ReadUnkOffsetAndValue_(IBinaryReader br) {
    this.UnkOffset = br.ReadUInt32();
    br.ScopedReadAt(this.UnkOffset + 16, () => this.UnkValue = br.ReadUInt16());
  }

  [WLogic]
  private void WriteUnkOffsetAndValue_(IBinaryWriter bw) {
    this.unkLabel_ = bw.CreateLabel();
    bw.WritePointerToLabel(IntegerType.UInt32, this.unkLabel_);
    bw.DeferToQueue(
        "zsiCmb",
        bw2 => {
          bw2.MarkLabel(this.unkLabel_);
          bw2.WriteZeros(16);
          bw2.WriteUInt16(this.UnkValue);
        });
  }
}