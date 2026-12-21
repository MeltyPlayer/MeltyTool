using schema.binary;
using schema.binary.attributes;

namespace gm.schema.dataWin.chunk.sprt;

[BinarySchema]
public sealed partial class Sprt : IBinaryDeserializable {
  [ElementCount<uint>]
  [RPointersToElements<uint>]
  public Sprite[] Elements { get; set; }
}