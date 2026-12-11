using fin.schema.data;

using schema.binary;
using schema.binary.attributes;


namespace jsystem.schema.j3dgraph.bmd.drw1;

[BinarySchema]
[PositionOrigin]
[Endianness(Endianness.BigEndian)]
public partial class Drw1 : IBinaryConvertible {
  private readonly AutoStringMagicUInt32SizedSection<Drw1Data> impl_ =
      new("DRW1") {TweakReadSize = -8};

  [Ignore]
  public Drw1Data Data => this.impl_.Data;
}

[BinarySchema]
public sealed partial class Drw1Data : IBinaryConvertible {
  [WElementCountOf(nameof(IsWeighted))]
  [WElementCountOf(nameof(Data))]
  private ushort count_;

  private readonly ushort padding_ = ushort.MaxValue;

  [WPointerTo(nameof(IsWeighted))]
  private uint isWeightedOffset_;

  [WPointerTo(nameof(Data))]
  private uint dataOffset_;

  [IntegerFormat(SchemaIntegerType.Byte)]
  [RElementCount(nameof(count_))]
  [RAtPointer(nameof(isWeightedOffset_))]
  public bool[] IsWeighted { get; set; }

  [RElementCount(nameof(count_))]
  [RAtPointer(nameof(dataOffset_))]
  public ushort[] Data { get; set; }
}