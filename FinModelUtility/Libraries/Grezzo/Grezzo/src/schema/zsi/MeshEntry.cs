using grezzo.schema.cmb;

using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.zsi;

[BinarySchema]
public sealed partial class MeshEntry : IZsiSection, IBinaryDeserializable {
  public short XMax { get; set; }
  public short ZMax { get; set; }
  public short XMin { get; set; }
  public short ZMin { get; set; }
  public int OpaqueMeshOffset { get; set; }
  public int TranslucentMeshOffset { get; set; }

  [RAtPositionOrNull(nameof(OpaqueMeshOffset))]
  public Cmb? OpaqueMesh { get; set; }

  [RAtPositionOrNull(nameof(TranslucentMeshOffset))]
  public Cmb? TranslucentMesh { get; set; }
}