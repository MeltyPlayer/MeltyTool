using schema.binary;
using schema.binary.attributes;

namespace shockwave3d.schema.w3d;

[BinarySchema]
public partial struct W3dString : IBinaryConvertible {
  [StringLengthSource(SchemaIntegerType.UINT16)]
  public string Value { get; set; }
}
