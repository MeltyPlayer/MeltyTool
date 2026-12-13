using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.cmb.vatr;

[BinarySchema]
public sealed partial class AttributeSlice : IBinaryConvertible {
  [WElementCountOf(nameof(Bytes))]
  public uint Size { get; private set; }

  [WPointerTo(nameof(Bytes))]
  public uint StartOffset { get; private set; }

  [WDeferTo("vatrData")]
  [RAtPointer(nameof(StartOffset))]
  [RElementCount(nameof(Size))]
  public byte[] Bytes { get; private set; }
}