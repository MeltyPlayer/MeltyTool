using fin.schema;

using schema.binary;
using schema.binary.attributes;

namespace sm64ds.schema.bmd;

/// <summary>
///   Shamelessly stolen from:
///   https://kuribo64.net/get.php?id=KBNyhM0kmNiuUBb3
/// </summary>
[BinarySchema]
public sealed partial class Palette : IBinaryDeserializable {
  private uint nameOffset_;

  [NullTerminated]
  [RAtPosition(nameof(nameOffset_))]
  public string Name { get; set; }

  private uint dataOffset_;
  private uint dataLength_;

  [RAtPosition(nameof(dataOffset_))]
  [RSequenceLength(nameof(dataLength_))]
  public byte[] Data { get; set; }

  [Unknown]
  public uint Unknown { get; set; }
}