using schema.binary;
using schema.binary.attributes;

namespace glo.schema;

[BinarySchema]
public sealed partial class GloMeshPointers : IBinaryConvertible {
  [If(IntegerType.UInt16)]
  public GloMesh? Child { get; set; }

  [If(IntegerType.UInt16)]
  public GloMesh? Next { get; set; }
}