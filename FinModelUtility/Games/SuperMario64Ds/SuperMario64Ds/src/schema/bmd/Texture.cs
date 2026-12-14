using schema.binary;
using schema.binary.attributes;

namespace sm64ds.schema.bmd;

public enum TextureType {
  A3_I5 = 1,
  PALETTE_4 = 2,
  PALETTE_16 = 3,
  PALETTE_256 = 4,
  TEX_4X4 = 5,
  A5_I3 = 6,
  DIRECT = 7
}

[BitFieldSchema<uint>(AllowUnusedBits = true)]
public partial struct TextureParametersBits : IBinaryDeserializable {
  [PadBits(26)]
  [Bits(3)]
  public partial TextureType TextureType { get; set; }

  [Bits(1)]
  public partial bool UseTransparentColor0 { get; set; }
}

/// <summary>
///   Shamelessly stolen from:
///   https://kuribo64.net/get.php?id=KBNyhM0kmNiuUBb3
/// </summary>
[BinarySchema]
public sealed partial class Texture : IBinaryDeserializable {
  private uint nameOffset_;

  [NullTerminated]
  [RAtPointer(nameof(nameOffset_))]
  public string Name { get; set; }

  private uint dataOffset_;
  private uint rawDataLength_;

  public ushort Width { get; set; }
  public ushort Height { get; set; }

  public TextureParametersBits Parameters { get; set; }

  [Ignore]
  public TextureType TextureType => this.Parameters.TextureType;

  [Ignore]
  public bool UseTransparentColor0 => this.Parameters.UseTransparentColor0;

  [Ignore]
  private uint TrueDataLength_ {
    get {
      if (this.TextureType == TextureType.TEX_4X4) {
        var blockCount = this.rawDataLength_ / 4;
        return blockCount * 4 + blockCount * 2;
      }

      return this.rawDataLength_;
    }
  }

  [RAtPointer(nameof(dataOffset_))]
  [RElementCount(nameof(TrueDataLength_))]
  public byte[] Data { get; set; }
}