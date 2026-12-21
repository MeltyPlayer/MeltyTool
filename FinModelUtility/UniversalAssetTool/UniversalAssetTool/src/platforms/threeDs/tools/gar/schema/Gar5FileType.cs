using schema.binary;
using schema.binary.attributes;

namespace uni.platforms.threeDs.tools.gar.schema;

public sealed partial class Gar5FileType : IGarFileType {
  public uint FileCount { get; }
  public int FirstFileIndex { get; }
  public int TypeNameOffset { get; }
  public string TypeName { get; }

  public IGarSubfile[] Files { get; }

  public Gar5FileType(
      IBinaryReader br,
      GarHeader header,
      int fileTypeIndex) {
    br.Position = header.FileTypesOffset + 8 * 4 * fileTypeIndex;
    var entry = br.ReadNew<Entry_>();

    this.FileCount = entry.FileCount;
    this.FirstFileIndex = entry.FirstFileIndex;
    this.TypeNameOffset = entry.TypeNameOffset;
    this.TypeName = entry.TypeName;

    this.Files = new IGarSubfile[this.FileCount];
    for (var i = 0; i < this.FileCount; ++i) {
      this.Files[i] = new Gar5Subfile(br, header, this, i);
    }
  }

  [BinarySchema]
  [FixedSize(32)]
  private sealed partial class Entry_ : IBinaryDeserializable {
    public uint FileCount { get; private set; }

    [SkipToPosition(8)]
    public int FirstFileIndex { get; private set; }

    public int TypeNameOffset { get; private set; }

    [RAtPointer(nameof(TypeNameOffset))]
    [NullTerminated]
    public string TypeName { get; private set; }
  }
}