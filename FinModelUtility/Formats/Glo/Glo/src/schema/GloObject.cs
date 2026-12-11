using schema.binary;
using schema.binary.attributes;

namespace glo.schema;

[BinarySchema]
public sealed partial class GloObject : IBinaryConvertible {
  [ElementCount(SchemaIntegerType.UInt16)]
  public GloAnimSeg[] AnimSegs { get; set; }

  [ElementCount(SchemaIntegerType.UInt16)]
  public GloMesh[] Meshes { get; set; }
}