using fin.schema;

using grezzo.schema.shpa.norm;
using grezzo.schema.shpa.posi;

using schema.binary;
using schema.binary.attributes;


namespace grezzo.schema.shpa;

[BinarySchema]
[Magic("shpa")]
[Endianness(Endianness.LittleEndian)]
[ProvideToContext]
[AlignEnd(0x10)]
public partial class Shpa : IBinaryConvertible {
  private readonly uint headerLength_ = 48;

  [Unknown]
  public uint unk0;

  private readonly uint animationCount_ = 1;

  [CharCount(16)]
  public string Name { get; set; }

  [Unknown]
  [WElementCountOf(nameof(Idxs.Indices))]
  public uint IdxsCount { get; private set; }


  [WPointerTo(nameof(Posi))]
  private uint posiOffset_;

  [WPointerTo(nameof(Norm))]
  private uint normOffset_;

  [WPointerTo(nameof(Idxs))]
  private uint idxsOffset_;


  [RAtPointer(nameof(posiOffset_))]
  public Posi Posi { get; } = new();

  [RAtPointer(nameof(normOffset_))]
  public Norm Norm { get; } = new();

  [RAtPointer(nameof(idxsOffset_))]
  public Idxs Idxs { get; } = new();
}