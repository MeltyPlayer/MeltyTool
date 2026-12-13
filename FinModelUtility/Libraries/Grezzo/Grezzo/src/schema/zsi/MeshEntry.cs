using grezzo.schema.cmb;

using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.zsi;

[BinarySchema]
public sealed partial class MeshEntry : IZsiSection, IBinaryConvertible {
  public short XMax { get; set; }
  public short ZMax { get; set; }
  public short XMin { get; set; }
  public short ZMin { get; set; }

  [WPointerToOrNull(nameof(OpaqueMesh))]
  public int OpaqueMeshOffset { get; set; }

  [WPointerToOrNull(nameof(TranslucentMesh))]
  public int TranslucentMeshOffset { get; set; }

  [WDeferTo("zsiCmb")]
  [RAtPointerOrNull(nameof(OpaqueMeshOffset))]
  public Cmb? OpaqueMesh { get; set; }

  [WDeferTo("zsiCmb")]
  [RAtPointerOrNull(nameof(TranslucentMeshOffset))]
  public Cmb? TranslucentMesh { get; set; }
}