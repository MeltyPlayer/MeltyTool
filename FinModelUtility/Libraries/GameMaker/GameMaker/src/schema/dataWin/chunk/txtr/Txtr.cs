using schema.binary;
using schema.binary.attributes;

namespace gm.schema.dataWin.chunk.txtr;

/// <summary>
///   Shamelessly stolen from:
///   https://github.com/puggsoy/GMS-Explorer/blob/master/GMS%20Explorer/Chunks/TXTR.cs
/// </summary>
[BinarySchema]
public sealed partial class Txtr : IBinaryDeserializable {
  [ElementCount<uint>]
  [RPointersToElements<uint>]
  public SpriteSheet[] Elements { get; set; }
}