using schema.binary;

namespace sysdolphin.schema;

public sealed class Dat : IBinaryDeserializable {
  private const bool IGNORE_ERROR_SUBFILES = true;

  public LinkedList<DatSubfile> Subfiles { get; } = [];

  public void Read(IBinaryReader br) {
    do {
      if (!IGNORE_ERROR_SUBFILES) {
        var offset = br.Position;
        br.PushPositionScope();
        var subfile = br.ReadNew<DatSubfile>();
        br.PopPositionScope();

        this.Subfiles.AddLast(subfile);
        br.Position = offset + subfile.FileSize;
        br.Align(0x20);
      } else {
        var offset = br.Position;
        try {
          br.PushPositionScope();
          var subfile = br.ReadNew<DatSubfile>();
          br.PopPositionScope();

          this.Subfiles.AddLast(subfile);
          br.Position = offset + subfile.FileSize;
          br.Align(0x20);
        } catch (Exception e) {
          br.PopPositionScope();
          br.Position = offset;
          break;
        }
      }
    } while (!br.Eof);
  }
}