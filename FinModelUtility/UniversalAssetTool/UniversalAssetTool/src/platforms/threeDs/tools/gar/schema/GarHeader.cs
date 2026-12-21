using schema.binary;
using schema.binary.attributes;

namespace uni.platforms.threeDs.tools.gar.schema;

[BinarySchema]
public sealed partial class GarHeader : IBinaryDeserializable {
  [Magic("GAR")]
  public byte Version { get; private set; }

  public int Size { get; private set; }

  public short FileTypeCount { get; private set; }
  public short FileCount { get; private set; }

  public int FileTypesOffset { get; private set; }
  public int FileMetadataOffset { get; private set; }
  public int DataOffset { get; private set; }
}