using schema.binary;
using schema.binary.attributes;

namespace fin.schema.data;

[BinarySchema]
public sealed partial class PassThruStringMagicUInt32SizedSection<T>(
    string magic,
    T data) : IMagicSection<T>
    where T : IBinaryConvertible {
  private string MagicAsserter_ => this.Magic;

  [Ignore]
  public string Magic { get; set; } = magic;

  private readonly PassThruUInt32SizedSection<T> impl_ = new(data);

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