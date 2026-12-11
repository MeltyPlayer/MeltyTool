using System.Numerics;

using schema.binary;
using schema.binary.attributes;

namespace glo.schema;

[BinarySchema]
public sealed partial class GloMesh : IBinaryConvertible {
  [CharCount(24)]
  public string Name { get; set; }

  [ElementCount(SchemaIntegerType.UInt16)]
  public GloXyzKey[] MoveKeys { get; set; }

  [ElementCount(SchemaIntegerType.UInt16)]
  public GloScaleKey[] ScaleKeys { get; set; }

  [ElementCount(SchemaIntegerType.UInt16)]
  public GloQuaternionKey[] RotateKeys { get; set; }

  [ElementCount(SchemaIntegerType.UInt16)]
  public Vector3[] Vertices { get; set; }

  [ElementCount(SchemaIntegerType.UInt16)]
  public GloFace[] Faces { get; set; }

  [ElementCount(SchemaIntegerType.UInt16)]
  public GloSprite[] Sprites { get; set; }

  [NumberFormat(SchemaNumberType.UNorm8)]
  public float MeshTranslucency { get; set; }

  private readonly byte padding_ = 0;

  public GloObjectFlags MeshFlags { get; set; }

  public GloMeshPointers Pointers { get; } = new();
}