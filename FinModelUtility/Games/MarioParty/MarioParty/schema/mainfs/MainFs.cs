using schema.binary;
using schema.binary.attributes;

namespace mp64.schema.mainfs;

[BinarySchema]
[BasePositionScope]
public sealed partial class MainFs : IBinaryDeserializable {
  [ElementCount<uint>]
  [RPointersToElements<uint>]
  public MainFsDirectory[] Directories { get; set; }
}