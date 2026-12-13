using schema.binary;
using schema.binary.attributes;

namespace glo.schema;

[BinarySchema]
[Magic("GLO\0")]
[Endianness(Endianness.LittleEndian)]
public sealed partial class Glo : IBinaryConvertible {
  public ushort Version { get; set; }

  [ElementCount(IntegerType.UInt16)]
  public GloObject[] Objects { get; set; }
}