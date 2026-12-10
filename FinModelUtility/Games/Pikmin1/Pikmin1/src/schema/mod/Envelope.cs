using schema.binary;
using schema.binary.attributes;

namespace pikmin1.schema.mod;

[BinarySchema]
public sealed partial class IndexAndWeight : IBinaryConvertible {
  public ushort index;
  public float weight;
}

[BinarySchema]
public sealed partial class Envelope : IBinaryConvertible {
  [SequenceLength(SchemaIntegerType.UINT16)]
  public IndexAndWeight[] indicesAndWeights;
}