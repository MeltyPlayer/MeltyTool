using f3dzex2.displaylist.opcodes;
using f3dzex2.image;

using fin.image;

using schema.binary;
using schema.binary.attributes;

namespace pm.schema.maps;

/// <summary>
///   Shamelessly stolen from:
///   https://github.com/magcius/noclip.website/blob/main/src/PaperMario64/tex.ts
/// </summary>
[BinarySchema]
public sealed partial class TextureArchive : IBinaryDeserializable {
  [RUntilEof]
  public TextureEnvironment[] TextureEnvironments { get; set; }
}

public enum ImageStorageType : byte {
  ONE,
  MIPMAPS,
  TWO_SAME_SETTINGS,
  TWO_DIFFERENT_SETTINGS,
}

[BitFieldSchema<uint>]
public partial struct TextureDimensionAttr : IBinaryDeserializable {
  [Bits(16)]
  public partial ushort Primary { get; set; }

  [Bits(16)]
  public partial ushort Secondary { get; set; }
}

[BitFieldSchema<uint>(AllowUnusedBits = true)]
public partial struct TextureAttr2 : IBinaryDeserializable {
  [Bits(4)]
  public partial N64ColorFormat Format0 { get; set; }

  [Bits(4)]
  public partial N64ColorFormat Format1 { get; set; }

  [Bits(8)]
  public partial byte CombineMode { get; set; }

  [Bits(4)]
  public partial ImageStorageType ImageStorageType { get; set; }
}

[BitFieldSchema<uint>]
public partial struct TextureAttr3 : IBinaryDeserializable {
  [Bits(4)]
  public partial byte TexFilter { get; set; }

  [PadBits(4)]
  [Bits(4)]
  public partial F3dWrapMode WrapModeT0 { get; set; }

  [Bits(4)]
  public partial F3dWrapMode WrapModeT1 { get; set; }

  [Bits(4)]
  public partial F3dWrapMode WrapModeS0 { get; set; }

  [Bits(4)]
  public partial F3dWrapMode WrapModeS1 { get; set; }

  [Bits(4)]
  public partial BitsPerTexel Size0 { get; set; }

  [Bits(4)]
  public partial BitsPerTexel Size1 { get; set; }
}

[BinarySchema]
public sealed partial class TextureEnvironment : IBinaryDeserializable {
  [CharCount(0x20)]
  public string Name { get; set; }

  public TextureDimensionAttr Attr0 { get; set; }
  public TextureDimensionAttr Attr1 { get; set; }
  public TextureAttr2 Attr2 { get; set; }
  public TextureAttr3 Attr3 { get; set; }

  [Ignore]
  public ImageStorageType ImageStorageType => this.Attr2.ImageStorageType;

  [Ignore]
  public byte CombineMode => this.Attr2.CombineMode;

  [Ignore]
  public byte TexFilter => this.Attr3.TexFilter;

  [Ignore]
  public (Image, Image?) Images { get; set; }

  [RLogic]
  public void ReadImages_(IBinaryReader br) {
    switch (this.ImageStorageType) {
      case ImageStorageType.ONE: {
        this.Images = (
            Image.CreateOneFromAttrs(
                br,
                this.Attr0.Primary,
                this.Attr1.Primary,
                this.Attr2.Format0,
                this.Attr3.Size0,
                this.Attr3.WrapModeS0,
                this.Attr3.WrapModeT0),
            null
        );
        break;
      }
      case ImageStorageType.MIPMAPS: {
        var mipmapCount = 0;

        var widthCap = 32 >>> (int) this.Attr3.Size0;
        var widthIter = this.Attr0.Primary;
        while (true) {
          ++mipmapCount;
          if (widthIter < widthCap) {
            break;
          }

          widthIter /= 2;
        }

        this.Images = (
            Image.CreateOneFromAttrs(
                br,
                this.Attr0.Primary,
                this.Attr1.Primary,
                this.Attr2.Format0,
                this.Attr3.Size0,
                this.Attr3.WrapModeS0,
                this.Attr3.WrapModeT0,
                mipmapCount),
            null
        );
        break;
      }
      case ImageStorageType.TWO_SAME_SETTINGS: {
        this.Images = Image.CreateTwoFromAttrs(
            br,
            this.Attr0.Primary,
            this.Attr1.Primary,
            this.Attr2.Format0,
            this.Attr3.Size0,
            this.Attr3.WrapModeS0,
            this.Attr3.WrapModeT0);
        break;
      }
      case ImageStorageType.TWO_DIFFERENT_SETTINGS: {
        this.Images = (
            Image.CreateOneFromAttrs(
                br,
                this.Attr0.Primary,
                this.Attr1.Primary,
                this.Attr2.Format0,
                this.Attr3.Size0,
                this.Attr3.WrapModeS0,
                this.Attr3.WrapModeT0),
            Image.CreateOneFromAttrs(
                br,
                this.Attr0.Secondary,
                this.Attr1.Secondary,
                this.Attr2.Format1,
                this.Attr3.Size1,
                this.Attr3.WrapModeS1,
                this.Attr3.WrapModeT1)
            );
        break;
      }
      default: 
        throw new ArgumentOutOfRangeException();
    }
  }
}

public sealed class Image {
  public required IReadOnlyImage[] Mipmaps { get; init; }
  public required F3dWrapMode WrapModeS { get; init; }
  public required F3dWrapMode WrapModeT { get; init; }

  public static Image CreateOneFromAttrs(
      IBinaryReader br,
      ushort width,
      ushort height,
      N64ColorFormat format,
      BitsPerTexel size,
      F3dWrapMode wrapModeS,
      F3dWrapMode wrapModeT,
      int mipmapCount = 1) {
    var mipmaps = new IImage[mipmapCount];
    N64ImageParser.ParseMultiple(mipmaps, format, size, br, width, height, true);

    return new Image {
        Mipmaps = mipmaps,
        WrapModeS = wrapModeS,
        WrapModeT = wrapModeT,
    };
  }

  public static (Image, Image) CreateTwoFromAttrs(
      IBinaryReader br,
      ushort width,
      ushort height,
      N64ColorFormat format,
      BitsPerTexel size,
      F3dWrapMode wrapModeS,
      F3dWrapMode wrapModeT) {
    height >>>= 1;

    var images = new IImage[2];
    N64ImageParser.ParseMultiple(images, format, size, br, width, height);

    return (new Image {
        Mipmaps = [images[0]],
        WrapModeS = wrapModeS,
        WrapModeT = wrapModeT,
    }, new Image {
        Mipmaps = [images[1]],
        WrapModeS = wrapModeS,
        WrapModeT = wrapModeT,
    });
  }

  private Image() { }
}