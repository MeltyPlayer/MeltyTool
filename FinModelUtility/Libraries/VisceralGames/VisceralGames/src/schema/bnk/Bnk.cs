using schema.binary;
using schema.binary.attributes;

namespace visceral.schema.bnk;

[BinarySchema]
public sealed partial class Bnk : IBinaryDeserializable {
  [SkipToPosition(0x24)]
  public uint AnimationHeaderCount { get; private set; }

  [SkipToPosition(0x2C)]
  public uint AnimationDataCount { get; private set; }
}