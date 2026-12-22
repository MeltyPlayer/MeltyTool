using fin.math;
using fin.schema.color;
using fin.schema.vector;

using schema.binary;
using schema.binary.attributes;

namespace sonicadventure.schema.model;

public enum PolyType {
  TRIANGLES = 0,
  QUADS = 1,
  TRIANGLE_STRIP1 = 2,
  TRIANGLE_STRIP2 = 3,
}

/// <summary>
///   Shamelessly stolen from:
///   https://info.sonicretro.org/SCHG:Sonic_Adventure/Model_Format
/// </summary>
[BinarySchema]
public sealed partial class Mesh : IBinaryDeserializable {
  [InjectFromContext]
  private SaKeyContext? keyContext_;

  [Ignore]
  private uint Key_ => this.keyContext_?.Key ?? 0;

  public ushort PolyTypeAndMaterialId { get; set; }

  [Ignore]
  public ushort MaterialId
    => this.PolyTypeAndMaterialId.ExtractFromRight(0, 14);

  [Ignore]
  public PolyType PolyType
    => (PolyType) this.PolyTypeAndMaterialId.ExtractFromRight(14, 2);

  public ushort PolyCount { get; private set; }

  private uint polyOffset_;
  private uint pAttrOffset_;
  private uint polyNormalOffset_;
  private uint vertexColorsOffset_;
  private uint uvsOffset_;
  private uint unused_;

  [Ignore]
  private bool IsStrip_
    => this.PolyType is PolyType.TRIANGLE_STRIP1 or PolyType.TRIANGLE_STRIP2;

  [RAtPointerOrNull(nameof(polyOffset_),
                     PointerOriginMember = nameof(Key_),
                     NullIfZeroResolved = true)]
  [RIf(nameof(PolyType), IfCompare.Equal, PolyType.TRIANGLES)]
  [RElementCount(nameof(PolyCount))]
  private TrianglesPoly[]? trianglesPolys_;

  [RAtPointerOrNull(nameof(polyOffset_),
                     PointerOriginMember = nameof(Key_),
                     NullIfZeroResolved = true)]
  [RIf(nameof(PolyType), IfCompare.Equal, PolyType.QUADS)]
  [RElementCount(nameof(PolyCount))]
  private QuadsPoly[]? quadsPolys_;

  [RAtPointerOrNull(nameof(polyOffset_),
                     PointerOriginMember = nameof(Key_),
                     NullIfZeroResolved = true)]
  [RIf(nameof(IsStrip_))]
  [RElementCount(nameof(PolyCount))]
  private TriangleStripPoly[]? triangleStripPolys_;

  [Ignore]
  public IPoly[] Polys
    => this.trianglesPolys_ ??
       (IPoly[]?) this.quadsPolys_ ??
       this.triangleStripPolys_ ??
       [];

  [Ignore]
  private int VertexCount_
    => this.PolyType switch {
        PolyType.TRIANGLES => 3 * this.PolyCount,
        PolyType.QUADS => 4 * this.PolyCount,
        PolyType.TRIANGLE_STRIP1 or PolyType.TRIANGLE_STRIP2 =>
            (this.triangleStripPolys_ ?? []).Sum(t => t.NumStrips),
        _ => 0,
    };

  [RAtPointerOrNull(nameof(vertexColorsOffset_),
                     PointerOriginMember = nameof(Key_),
                     NullIfZeroResolved = true)]
  [RElementCount(nameof(VertexCount_))]
  public Argb32[]? VertexColors { get; private set; }

  [RAtPointerOrNull(nameof(uvsOffset_),
                     PointerOriginMember = nameof(Key_),
                     NullIfZeroResolved = true)]
  [RElementCount(nameof(VertexCount_))]
  public Vector2s[]? Uvs { get; private set; }
}