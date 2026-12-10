using fin.schema;

using schema.binary;
using schema.binary.attributes;

namespace mp64.schema.mainfs;

[BinarySchema]
[PositionScope]
public sealed partial class MainFs : IBinaryDeserializable {
  [SequenceLength(SchemaIntegerType.UINT32)]
  public RPointer<MainFsDirectory>[] Directories { get; set; }
}