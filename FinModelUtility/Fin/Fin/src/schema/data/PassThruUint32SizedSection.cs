using schema.binary;

namespace fin.schema.data;

public sealed class PassThruUInt32SizedSection<T>(T data) : ISizedSection<T>
    where T : IBinaryConvertible {
  public uint Size { get; private set; }
  public T Data { get; set; } = data;

  public int TweakReadSize { get; set; }

  public void Read(IBinaryReader br) {
    this.Size = br.ReadUInt32();

    var tweakedSize = this.Size + this.TweakReadSize;
    var basePosition = br.Position;
    br.ScopedReadAt(br.Position, (int) tweakedSize, () => this.Data.Read(br));

    br.Position = basePosition + tweakedSize;
  }

  public void Write(IBinaryWriter bw) {
    var sizePatch = bw.ReservePatch(SchemaIntegerType.UInt32);
    var size = bw.ScopedWrite(() => this.Data.Write(bw));
    bw.ResolvePatch(sizePatch, checked((uint) (size - this.TweakReadSize)));
  }
}