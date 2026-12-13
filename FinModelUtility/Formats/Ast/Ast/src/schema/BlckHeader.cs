using fin.schema;

using schema.binary;
using schema.binary.attributes;

namespace ast.schema;

[BinarySchema]
[Magic("BLCK")]
public sealed partial class BlckHeader : IBinaryConvertible {
  public uint BlockSizeInBytes { get; private set; }

  [Unknown]
  public uint Unknown1 { get; private set; }

  [Unknown]
  public uint Unknown2 { get; private set; }

  [Unknown]
  public byte[] Unknowns { get; } = new byte[0x10];
}