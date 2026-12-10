using schema.binary;
using schema.binary.attributes;

namespace fin.schema.data;

public sealed class PassThruReadOnlyJankSizedSection<T>(T data)
    : IReadOnlySizedSection<T>
    where T : IBinaryDeserializable {
  public uint Size { get; private set; }
  public bool UseSize { get; set; } = false;

  public T Data { get; set; } = data;

  public int TweakReadSize { get; set; }

  public void Read(IBinaryReader br) {
    this.Size = br.ReadUInt32();

    if (this.UseSize) {
      var tweakedSize = this.Size + this.TweakReadSize;
      var basePosition = br.Position;
      br.ScopedReadAt(br.Position, (int) tweakedSize, () => this.Data.Read(br));

      br.Position = basePosition + tweakedSize;
    } else {
      br.ScopedReadAt(br.Position, () => this.Data.Read(br));
    }
  }
}

[BinarySchema]
public sealed partial class PassThruReadOnlyStringMagicJankSizedSection<T>(
    string magic,
    T data) : IReadOnlyMagicSection<T>
    where T : IBinaryDeserializable {
  private string MagicAsserter_ => this.Magic;

  [Ignore]
  public string Magic { get; set; } = magic;

  private readonly PassThruReadOnlyJankSizedSection<T> impl_ = new(data);

  [Ignore]
  public int TweakReadSize {
    get => this.impl_.TweakReadSize;
    set => this.impl_.TweakReadSize = value;
  }

  [Ignore]
  public uint Size => this.impl_.Size;

  [Ignore]
  public T Data {
    get => this.impl_.Data;
    set => this.impl_.Data = value;
  }
}

