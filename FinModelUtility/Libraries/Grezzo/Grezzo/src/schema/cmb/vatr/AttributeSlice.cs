using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.cmb.vatr;

[BinarySchema]
public sealed partial class AttributeSlice : IBinaryDeserializable {
  public uint Size { get; private set; }
  public uint StartOffset { get; private set; }

  [RAtPointer(nameof(StartOffset))]
  [RElementCount(nameof(Size))]
  public byte[] Bytes { get; private set; }
}