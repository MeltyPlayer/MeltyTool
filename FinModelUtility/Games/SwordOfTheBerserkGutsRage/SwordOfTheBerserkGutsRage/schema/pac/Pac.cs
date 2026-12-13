using schema.binary;
using schema.binary.attributes;

namespace berserkDc.schema.pac;

[BinarySchema]
[Endianness(Endianness.LittleEndian)]
public partial class Pac : IBinaryConvertible {
  [ElementCount(IntegerType.UInt32)]
  [PointersToElements(IntegerType.UInt32)]
  public Chunk[] Chunks { get; set; }
}

[BinarySchema]
public partial class Chunk : IBinaryConvertible { }