using schema.binary;

namespace fin.schema.data;

public sealed class PassThruReadOnlyUInt32SizedSection<T>(T data)
    : IReadOnlySizedSection<T>
    where T : IBinaryDeserializable {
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
}

