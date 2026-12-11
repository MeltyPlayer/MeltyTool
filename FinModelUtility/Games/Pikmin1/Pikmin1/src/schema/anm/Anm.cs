using schema.binary;
using schema.binary.attributes;

namespace pikmin1.schema.anm {
  [BinarySchema]
  public sealed partial class Anm : IBinaryConvertible {
    [ElementCount(SchemaIntegerType.UInt32)]
    public DcxWrapper[] Wrappers { get; set; }
  }
}