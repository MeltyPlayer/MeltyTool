using System.IO;

using fin.schema;

using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.cmb.qtrs;

/// <summary>
///   Quadtree spatial chunk ("qtrs" = quadtree).
/// </summary>
[BinarySchema]
public sealed partial class Qtrs : IBinaryConvertible {
  private readonly QtrsChunk chunk_ = new();

  // Always 4 trailing zero bytes outside chunkSize_ (0x34) in all checked
  // .cmb files > OoT3D.
  private readonly uint trailingPadding_ = 0;

  [Ignore]
  public uint unk0 {
    get => this.chunk_.unk0;
    set => this.chunk_.unk0 = value;
  }

  [Ignore]
  public BoundingBox[] boundingBoxes {
    get => this.chunk_.boundingBoxes;
    set => this.chunk_.boundingBoxes = value;
  }

  [BinarySchema]
  [Magic("qtrs")]
  [BasePositionScope]
  private sealed partial class QtrsChunk : IBinaryConvertible {
    [WSizeOfBasePositionScope]
    private uint chunkSize_;

    [WElementCountOf(nameof(boundingBoxes))]
    private uint boundingBoxCount_;

    /// <summary>
    ///   Reserved header field at qtrs+0x0C; always 0 across all 5,270
    ///   checked MM3D/LM3D/Ever Oasis .cmb files.
    /// </summary>
    [Unknown]
    public uint unk0 { get; set; }

    [RElementCount(nameof(boundingBoxCount_))]
    public BoundingBox[] boundingBoxes { get; set; } = [];
  }
}