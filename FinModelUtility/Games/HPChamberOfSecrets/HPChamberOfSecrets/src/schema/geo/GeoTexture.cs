using fin.image;

using gx;
using gx.image;

using schema.binary;
using schema.binary.attributes;

namespace hpcos.schema.geo;

public enum GeoTextureFormat {
  RGB5A3 = 1,
  CMPR = 2,
  RGBA8 = 3,
}

[BinarySchema]
[FixedSize(SIZE)]
public sealed partial class GeoTexture : IBinaryDeserializable {
  public const int SIZE = 0xbc;

  [RPosition]
  public long Offset { get; private set; }

  [SkipToPosition(0x30)]
  public int Width { get; private set; }

  public int Height { get; private set; }

  private int wrapModes_;
  private int nameRelOffset_;

  [RAtPointer(nameof(nameRelOffset_), SelfRelative = true)]
  [NullTerminated]
  public string Name { get; private set; }

  [SkipToPosition(0x4c)]
  public GeoTextureFormat Format { get; private set; }

  [SkipToPosition(0x58)]
  [RPosition]
  private long dataPtrPos_;

  private int dataRelOffset_;

  [Ignore]
  public GxWrapMode WrapModeU => (GxWrapMode) (((this.wrapModes_ ^ 2) >> 1) & 1);

  [Ignore]
  public GxWrapMode WrapModeV => (GxWrapMode) (((this.wrapModes_ ^ 4) >> 2) & 1);

  [Ignore]
  public long DataOffset => this.dataPtrPos_ + this.dataRelOffset_;

  /// <summary>
  ///   Textures in unknown formats are kept so that texture indices still
  ///   line up, but can't be decoded.
  /// </summary>
  [Ignore]
  public bool IsSupported => Enum.IsDefined(this.Format);

  /// <summary>
  ///   Reads and decodes the top mip level. Image data is only read on demand,
  ///   since most callers only need a few of a GEO's textures, if any.
  /// </summary>
  public IImage ToImage(IBinaryReader br) {
    // The length field is sometimes 0, so the size of the top mip level is
    // calculated from the dimensions instead.
    (GxTextureFormat gxFormat, int tileWidth, int tileHeight, int tileSize)
        = this.Format switch {
            GeoTextureFormat.RGB5A3 => (GxTextureFormat.A3_RGB5, 4, 4, 32),
            GeoTextureFormat.CMPR => (GxTextureFormat.S3TC1, 8, 8, 32),
            GeoTextureFormat.RGBA8 => (GxTextureFormat.ARGB8, 4, 4, 64),
            _ => throw new NotSupportedException(
                $"Unsupported GEO texture format: {this.Format}"),
        };
    int dataLength = (this.Width + tileWidth - 1) / tileWidth *
                     ((this.Height + tileHeight - 1) / tileHeight) *
                     tileSize;

    // Some textures run off the end of the file, so pad them with zeroes.
    byte[] imageData = new byte[dataLength];
    br.Position = this.DataOffset;
    int availableLength
        = (int) Math.Clamp(br.Length - this.DataOffset, 0, dataLength);
    br.ReadBytes(imageData.AsSpan(0, availableLength));

    return new GxImageReader(this.Width, this.Height, gxFormat).ReadImage(
        imageData,
        Endianness.BigEndian);
  }
}
