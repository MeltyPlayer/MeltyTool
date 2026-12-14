using System.Numerics;

using schema.binary;
using schema.binary.attributes;

namespace glo.schema;

[BinarySchema]
public sealed partial class GloMesh : IBinaryConvertible {
  [CharCount(24)]
  public string Name { get; set; }

  [ElementCount<ushort>]
  public GloXyzKey[] MoveKeys { get; set; }

  [ElementCount<ushort>]
  public GloScaleKey[] ScaleKeys { get; set; }

  [ElementCount<ushort>]
  public GloQuaternionKey[] RotateKeys { get; set; }

  [ElementCount<ushort>]
  public Vector3[] Vertices { get; set; }

  [ElementCount<ushort>]
  public GloFace[] Faces { get; set; }

  [ElementCount<ushort>]
  public GloSprite[] Sprites { get; set; }

  [NumberFormat(NumberType.UNorm8)]
  public float MeshTranslucency { get; set; }

  [PadStart(1)]
  public GloObjectFlags MeshFlags { get; set; }

  public GloMeshPointers Pointers { get; } = new();
}