using fin.schema;

using schema.binary;
using schema.binary.attributes;

namespace mp64.schema.mainfs;

[BinarySchema]
[PositionScope]
public sealed partial class MainFsDirectory : IBinaryDeserializable {
  [SequenceLength(SchemaIntegerType.UINT32)]
  public RPointer<MainFsFile>[] Files { get; set; }
}