using System.Numerics;

using fin.schema;

using schema.binary;
using schema.binary.attributes;

namespace mp64.schema.form;

/// <summary>
///   Shamelessly stolen from:
///   https://github.com/PartyPlanner64/PartyPlanner64/blob/980d043217823d0e5901ee93d3a50e36f728db10/packages/lib/models/FORM.ts#L420
/// </summary>
[BinarySchema]
public sealed partial class Fac1Data : IBinaryDeserializable {
  private ushort faceCount_;

  [Unknown]
  public ushort Unk0 { get; set; }

  [Unknown]
  public uint Unk1 { get; set; }

  [RElementCount(nameof(faceCount_))]
  public Face[] Faces { get; set; }
}

[BinarySchema]
public sealed partial class Face : IBinaryDeserializable {
  private byte faceType_;

  [RIf(nameof(faceType_), IfCompare.Equal, (byte) 0x30)]
  [FixedSize(6)]
  private EmptySkip_? skip_;

  [Ignore]
  private int VtxEntryCount_ => this.faceType_ is 0x35 ? 4 : 3;

  [RIf(nameof(faceType_), IfCompare.NotEqual, (byte) 0x30)]
  [RElementCount(nameof(VtxEntryCount_))]
  private VtxEntry[]? vtxEntries_;

  [Ignore]
  public VtxEntry[] VtxEntries => this.vtxEntries_ ?? [];

  public short MaterialIndex { get; set; }
  public short AtrIndex { get; set; }

  [Unknown]
  public byte Unk { get; set; }

  [BinarySchema]
  private sealed partial class EmptySkip_ : IBinaryDeserializable { }
}

[BinarySchema]
public sealed partial class VtxEntry : IBinaryConvertible {
  public ushort VertexIndex { get; set; }
  public short MaterialIndex { get; set; }
  public Vector2 Uv { get; set; }
}