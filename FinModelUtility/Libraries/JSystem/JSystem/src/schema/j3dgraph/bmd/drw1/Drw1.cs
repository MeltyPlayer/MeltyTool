using schema.binary;
using schema.binary.attributes;


namespace jsystem.schema.j3dgraph.bmd.drw1;

[BinarySchema]
[Magic("DRW1")]
[BasePositionScope]
[Endianness(Endianness.BigEndian)]
public partial class Drw1 : IBinaryConvertible {
  [ScopedSize<uint>(IncludedHeaderBytes = 8)]
  public Drw1Data Data { get; } = new();
}

[BinarySchema]
public sealed partial class Drw1Data : IBinaryConvertible {
  [WElementCountOf(nameof(IsWeighted))]
  [WElementCountOf(nameof(Data))]
  private ushort count_;

  [PadStart(2, FillByte = 0xFF)]
  [WPointerTo(nameof(IsWeighted))]
  private uint isWeightedOffset_;

  [WPointerTo(nameof(Data))]
  private uint dataOffset_;

  [IntegerFormat<byte>]
  [RElementCount(nameof(count_))]
  [RAtPointer(nameof(isWeightedOffset_))]
  public bool[] IsWeighted { get; set; }

  [RElementCount(nameof(count_))]
  [RAtPointer(nameof(dataOffset_))]
  public ushort[] Data { get; set; }
}