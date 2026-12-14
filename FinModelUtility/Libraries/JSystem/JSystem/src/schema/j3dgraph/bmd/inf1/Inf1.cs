using fin.schema;
using schema.binary;
using schema.binary.attributes;


namespace jsystem.schema.j3dgraph.bmd.inf1;

[BinarySchema]
[Magic("INF1")]
[BasePositionScope]
[Endianness(Endianness.BigEndian)]
public partial class Inf1 : IBinaryConvertible {
  [ScopedSize<uint>(IncludedHeaderBytes = 8)]
  public Inf1Data Data { get; } = new();
}

[BinarySchema]
public sealed partial class Inf1Data : IBinaryConvertible {
  public ushort ScalingRule;

  [Unknown]
  [PadStart(2, FillByte = 0xFF)]
  public uint Unknown2;

  public uint NrVertex;

  [WPointerTo(nameof(Entries))]
  private uint entryoffset_;

  private static bool IsTerminator_(Inf1Entry entry)
    => entry.Type == Inf1EntryType.TERMINATOR;

  [UntilPredicate(nameof(IsTerminator_), IncludeTerminator = true)]
  [RAtPointer(nameof(entryoffset_))]
  public Inf1Entry[] Entries { get; set; }
}