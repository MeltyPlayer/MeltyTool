using fin.schema;

using schema.binary;
using schema.binary.attributes;

namespace mp64.schema.mainfs;

[BinarySchema]
[PositionOrigin]
public sealed partial class MainFs : IBinaryDeserializable {
  [ElementCount(SchemaIntegerType.UInt32)]
  public RPointer<MainFsDirectory>[] Directories { get; set; }
}