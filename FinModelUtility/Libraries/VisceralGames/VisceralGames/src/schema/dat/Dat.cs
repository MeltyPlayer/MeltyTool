using schema.binary;
using schema.binary.attributes;

namespace visceral.schema.dat;

[BinarySchema]
[Magic("BIGH")]
public sealed partial class Dat : IBinaryConvertible {
}