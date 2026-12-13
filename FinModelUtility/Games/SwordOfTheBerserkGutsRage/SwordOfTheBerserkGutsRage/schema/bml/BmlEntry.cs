using fin.schema;

using schema.binary;
using schema.binary.attributes;

namespace berserkDc.schema.bml;

[BinarySchema]
[PadEnd(12)]
public sealed partial class BmlEntry : IBinaryDeserializable {
  [CharCount(20)]
  public string Name { get; set; }

  public uint CompressedSize { get; set; }

  [Unknown]
  public uint Unknown { get; set; }

  public uint DecompressedSize { get; set; }
  public uint PvmCompressed { get; set; }
  public uint PvmDeompressed { get; set; }
}