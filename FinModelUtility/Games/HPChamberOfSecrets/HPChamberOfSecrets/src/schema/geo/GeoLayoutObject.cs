using System.Numerics;

using schema.binary;
using schema.binary.attributes;

namespace hpcos.schema.geo;

/// <summary>
///   An instance of a mesh placed within a level.
/// </summary>
[BinarySchema]
[FixedSize(SIZE)]
public sealed partial class GeoLayoutObject : IBinaryDeserializable {
  public const int SIZE = 0xa0;

  [SkipToPosition(0x04)]
  public Vector3 Position { get; private set; }

  [SkipToPosition(0x10)]
  public Vector3 RotationRadians { get; private set; }

  [SkipToPosition(0x30)]
  public Vector3 Scale { get; private set; }

  /// <summary>
  ///   Index of the mesh this object places, or -1 if it doesn't place one.
  /// </summary>
  [SkipToPosition(0x48)]
  public int MeshIndex { get; private set; }
}
