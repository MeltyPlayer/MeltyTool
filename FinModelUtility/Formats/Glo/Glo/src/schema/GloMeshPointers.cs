using schema.binary;
using schema.binary.attributes;

namespace glo.schema;

[BinarySchema]
public sealed partial class GloMeshPointers : IBinaryConvertible {
  [If<ushort>]
  public GloMesh? Child { get; set; }

  [If<ushort>]
  public GloMesh? Next { get; set; }
}