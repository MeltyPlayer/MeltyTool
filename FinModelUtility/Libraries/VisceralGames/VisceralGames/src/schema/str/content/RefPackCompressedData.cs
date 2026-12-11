using schema.binary;
using schema.binary.attributes;

namespace visceral.schema.str.content;

[BinarySchema]
public sealed partial class RefPackCompressedData : IContent {
  [ElementCount(SchemaIntegerType.UInt32)]
  public byte[] RawBytes { get; set; }
}