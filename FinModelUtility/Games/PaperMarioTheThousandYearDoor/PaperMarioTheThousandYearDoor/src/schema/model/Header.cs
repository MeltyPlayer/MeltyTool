using System.Numerics;

using schema.binary;
using schema.binary.attributes;

using ttyd.schema.model.blocks;

namespace ttyd.schema.model;

[BinarySchema]
public sealed partial class Header : IBinaryConvertible {
  public uint AnimationOffset { get; set; }

  [CharCount(64)]
  public string ModelFileName { get; set; }

  [CharCount(64)]
  public string TextureFileName { get; set; }

  [CharCount(64)]
  public string CreationDate { get; set; }

  public uint DisplayModeMask { get; set; }
  public uint Radius { get; set; }
  public uint Height { get; set; }

  public Vector3 BoundingBoxMin { get; set; }
  public Vector3 BoundingBoxMax { get; set;}

  [StructOfArrays]
  [ElementCount(25)]
  public (int Count, uint Offset)[] Blocks { get; set; }

  public int GetCount(BlockType blockType)
    => this.Blocks[(int) blockType].Count;

  public uint GetOffset(BlockType blockType)
    => this.Blocks[(int) blockType].Offset;
}