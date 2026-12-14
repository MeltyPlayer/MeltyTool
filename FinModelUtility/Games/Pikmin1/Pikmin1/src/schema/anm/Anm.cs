using schema.binary;
using schema.binary.attributes;

namespace pikmin1.schema.anm {
  [BinarySchema]
  public sealed partial class Anm : IBinaryConvertible {
    [ElementCount<uint>]
    public DcxWrapper[] Wrappers { get; set; }
  }
}