using fin.schema;

using schema.binary;
using schema.binary.attributes;

namespace mp64.schema.mainfs;

[BinarySchema]
[BasePositionScope]
public sealed partial class MainFsDirectory : IBinaryDeserializable {
  [ElementCount(IntegerType.UInt32)]
  public RPointer<MainFsFile>[] Files { get; set; }
}