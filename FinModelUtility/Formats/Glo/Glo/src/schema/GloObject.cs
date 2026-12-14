using schema.binary;
using schema.binary.attributes;

namespace glo.schema;

[BinarySchema]
public sealed partial class GloObject : IBinaryConvertible {
  [ElementCount<ushort>]
  public GloAnimSeg[] AnimSegs { get; set; }

  [ElementCount<ushort>]
  public GloMesh[] Meshes { get; set; }
}