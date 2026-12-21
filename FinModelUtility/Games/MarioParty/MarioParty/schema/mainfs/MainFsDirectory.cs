using schema.binary;
using schema.binary.attributes;

namespace mp64.schema.mainfs;

[BinarySchema]
[BasePositionScope]
public sealed partial class MainFsDirectory : IBinaryDeserializable {
  [ElementCount<uint>]
  [RPointersToElements<uint>]
  public MainFsFile[] Files { get; set; }
}