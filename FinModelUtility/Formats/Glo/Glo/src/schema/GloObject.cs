using schema.binary;
using schema.binary.attributes;

namespace glo.schema;

[BinarySchema]
public sealed partial class GloObject : IBinaryConvertible {
  [SequenceLength(SchemaIntegerType.UINT16)]
  public GloAnimSeg[] AnimSegs { get; set; }

  [SequenceLength(SchemaIntegerType.UINT16)]
  public GloMesh[] Meshes { get; set; }
}