using System.Numerics;

using fin.schema;

using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.cmb.qtrs;

/// <summary>
///   A 36-byte (0x24) quadtree node inside Qtrs, traversed in MM3D (0x5E23C8)
///   and LM3D (0x2F3490, 0x2F37B8).
/// </summary>
[BinarySchema]
public sealed partial class BoundingBox : IBinaryConvertible {
  /// <summary>
  ///   Reserved field at node+0x00 (always 0 in all checked .cmb files; skipped
  ///   by LM3D at 0x3033F4).
  /// </summary>
  [Unknown]
  public uint unk { get; private set; }

  public Vector3 min { get; private set; }
  public Vector3 max { get; private set; }

  /// <summary>
  ///   Child quadtree node indices (up to 4 children; -1 / 0xFFFF indicates a
  ///   leaf or unused child slot).
  /// </summary>
  [ElementCount(4)]
  public short[] childIndices { get; private set; } = new short[4];
}