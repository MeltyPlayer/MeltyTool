using fin.image;

using schema.binary;
using schema.binary.attributes;

namespace ttyd.schema.tpl;

[BinarySchema]
public sealed partial class Tpl : IBinaryDeserializable {
  private readonly TplHeader header_ = new();

  [SkipToPosition(nameof(header_.HeaderSize))]
  [RElementCount(nameof(header_.NumTextures))]
  private TplTextureEntry_[] entries_ = [];

  [Ignore]
  public IReadOnlyList<TplTexture> Textures
    => this.entries_
           .Select(e => new TplTexture {
               Header = e.Body.Header,
               Palette = null,
               Image = e.Body.Image,
           })
           .ToArray();

  [BinarySchema]
  private sealed partial class TplTextureEntry_ : IBinaryDeserializable {
    private uint headerOffset_;
    private uint paletteOffset_;

    [RAtPointer(nameof(headerOffset_))]
    public TplTextureBody_ Body { get; } = new();
  }

  [BinarySchema]
  private sealed partial class TplTextureBody_ : IBinaryDeserializable {
    [ProvideToContext]
    public TplTextureHeader Header { get; } = new();

    [RAtPointer(nameof(Header.DataOffset))]
    [BinaryConverter<TplImageConverter_>]
    public IImage Image { get; private set; } = null!;
  }

  private readonly struct TplImageConverter_(
      [InjectFromContext] TplTextureHeader header) : IBinaryConverter<IImage> {
    public IImage Read(IBinaryReader br)
      => new TplImageReader(header.Width, header.Height, header.Format)
          .ReadImage(br);

    public void Write(IBinaryWriter bw, IImage value)
      => throw new NotImplementedException();
  }
}