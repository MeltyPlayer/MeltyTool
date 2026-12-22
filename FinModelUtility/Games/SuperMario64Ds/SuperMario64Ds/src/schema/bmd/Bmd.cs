using fin.compression;

using schema.binary;
using schema.binary.attributes;

namespace sm64ds.schema.bmd;

/// <summary>
///   Shamelessly stolen from:
///   https://kuribo64.net/get.php?id=KBNyhM0kmNiuUBb3
/// </summary>
[BinarySchema]
[StreamTransform<Lz77BinaryTransform>]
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

  [RAtPointer(nameof(BonesOffset))]
  [RElementCount(nameof(BoneCount))]
  public Bone[] Bones { get; set; }

  [RAtPointer(nameof(DisplayListsOffset))]
  [RElementCount(nameof(DisplayListCount))]
  public DisplayList[] DisplayLists { get; set; }

  [RAtPointer(nameof(TexturesOffset))]
  [RElementCount(nameof(TextureCount))]
  public Texture[] Textures { get; set; }

  [RAtPointer(nameof(TexturePalettesOffset))]
  [RElementCount(nameof(TexturePaletteCount))]
  public Palette[] Palettes { get; set; }

  [RAtPointer(nameof(MaterialsOffset))]
  [RElementCount(nameof(MaterialCount))]
  public Material[] Materials { get; set; }

  [RAtPointer(nameof(boneMapOffset_))]
  [RElementCount(nameof(BoneCount))]
  public short[] TransformToBoneMap { get; set; }
}