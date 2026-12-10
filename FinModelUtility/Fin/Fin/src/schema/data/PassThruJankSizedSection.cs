using schema.binary;

namespace fin.schema.data;

public sealed class PassThruJankSizedSection<T>(T data) : ISizedSection<T>
    where T : IBinaryConvertible {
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

  public void Write(IBinaryWriter bw) {
    var sizePatch = bw.ReservePatch(SchemaIntegerType.UINT32);
    var size = bw.ScopedWrite(() => this.Data.Write(bw));
    bw.ResolvePatch(sizePatch, checked((uint) (size - this.TweakReadSize)));
  }
}