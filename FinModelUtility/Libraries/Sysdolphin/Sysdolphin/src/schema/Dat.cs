using schema.binary;

namespace sysdolphin.schema;

public sealed class Dat : IBinaryDeserializable {
  private const bool IGNORE_ERROR_SUBFILES = true;

  public LinkedList<DatSubfile> Subfiles { get; } = [];

  public void Read(IBinaryReader br) {
    do {
      if (!IGNORE_ERROR_SUBFILES) {
        var offset = br.Position;
        br.PushBasePositionScope();
        var subfile = br.ReadNew<DatSubfile>();
        br.PopBasePositionScope();

        this.Subfiles.AddLast(subfile);
        br.Position = offset + subfile.FileSize;
        br.Align(0x20);
      } else {
        var offset = br.Position;
        try {
          br.PushBasePositionScope();
          var subfile = br.ReadNew<DatSubfile>();
          br.PopBasePositionScope();

          this.Subfiles.AddLast(subfile);
          br.Position = offset + subfile.FileSize;
          br.Align(0x20);
        } catch (Exception e) {
          br.PopBasePositionScope();
          br.Position = offset;
          break;
        }
      }
    } while (!br.Eof);
  }
}