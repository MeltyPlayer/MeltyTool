using schema.binary;
using schema.binary.attributes;

namespace shockwave3d.schema.w3d;

[BinarySchema]
public partial struct W3dString : IBinaryConvertible {
  [CharCount(SchemaIntegerType.UInt16)]
  public string Value { get; set; }
}