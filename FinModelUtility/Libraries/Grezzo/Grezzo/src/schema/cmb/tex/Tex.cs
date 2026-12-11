using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.cmb.tex;

[BinarySchema]
public sealed partial class Tex : IBinaryConvertible {
  [ElementCount(SchemaIntegerType.UInt32)]
  public Texture[] textures { get; private set; }
}