using schema.binary;
using schema.binary.attributes;

namespace sm64ds.schema.bmd;

/// <summary>
///   Shamelessly stolen from:
///   https://kuribo64.net/get.php?id=KBNyhM0kmNiuUBb3
/// </summary>
[BinarySchema]
public sealed partial class Bmd : IBinaryDeserializable {
  public int ScaleFactor { get; set; }

  private uint BoneCount { get; set; }
  public uint BonesOffset { get; set; }

  private uint DisplayListCount { get; set; }
  public uint DisplayListsOffset { get; set; }

  private uint TextureCount { get; set; }
  public uint TexturesOffset { get; set; }

  private uint TexturePaletteCount { get; set; }
  public uint TexturePalettesOffset { get; set; }

  private uint MaterialCount { get; set; }
  public uint MaterialsOffset { get; set; }

  private uint boneMapOffset_;
  public uint TextureAndPaletteDataBlock { get; set; }

  [RAtPosition(nameof(BonesOffset))]
  [RSequenceLength(nameof(BoneCount))]
  public Bone[] Bones { get; set; }

  [RAtPosition(nameof(DisplayListsOffset))]
  [RSequenceLength(nameof(DisplayListCount))]
  public DisplayList[] DisplayLists { get; set; }

  [RAtPosition(nameof(TexturesOffset))]
  [RSequenceLength(nameof(TextureCount))]
  public Texture[] Textures { get; set; }

  [RAtPosition(nameof(TexturePalettesOffset))]
  [RSequenceLength(nameof(TexturePaletteCount))]
  public Palette[] Palettes { get; set; }

  [RAtPosition(nameof(MaterialsOffset))]
  [RSequenceLength(nameof(MaterialCount))]
  public Material[] Materials { get; set; }

  [RAtPosition(nameof(boneMapOffset_))]
  [RSequenceLength(nameof(BoneCount))]
  public short[] TransformToBoneMap { get; set; }
}