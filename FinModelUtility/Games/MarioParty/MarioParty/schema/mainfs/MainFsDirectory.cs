using fin.schema;

using schema.binary;
using schema.binary.attributes;

namespace mp64.schema.mainfs;

[BinarySchema]
[PositionOrigin]
public sealed partial class MainFsDirectory : IBinaryDeserializable {
  [ElementCount(SchemaIntegerType.UInt32)]
  public RPointer<MainFsFile>[] Files { get; set; }
}