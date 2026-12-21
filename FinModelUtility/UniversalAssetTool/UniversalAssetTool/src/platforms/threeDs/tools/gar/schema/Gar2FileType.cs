using schema.binary;
using schema.binary.attributes;

namespace uni.platforms.threeDs.tools.gar.schema;

public sealed partial class Gar2FileType : IGarFileType {
  public int FileCount { get; }
  public int FileListOffset { get; }
  public int TypeNameOffset { get; }
  public string TypeName { get; }

  public IGarSubfile[] Files { get; }

  public Gar2FileType(
      IBinaryReader br,
      GarHeader header,
      int fileTypeIndex) {
    br.Position = header.FileTypesOffset + 16 * fileTypeIndex;
    var entry = br.ReadNew<Entry_>();

    this.FileCount = entry.FileCount;
    this.FileListOffset = entry.FileListOffset;
    this.TypeNameOffset = entry.TypeNameOffset;
    this.TypeName = entry.TypeName;

    this.Files = new IGarSubfile[Math.Max(0, this.FileCount)];
    for (var i = 0; i < this.FileCount; ++i) {
      this.Files[i] = new Gar2Subfile(br, header, this, i);
    }
  }

  [BinarySchema]
  [FixedSize(16)]
  private sealed partial class Entry_ : IBinaryDeserializable {
    public int FileCount { get; private set; }
    public int FileListOffset { get; private set; }
    public int TypeNameOffset { get; private set; }

    [RAtPointer(nameof(TypeNameOffset))]
    [NullTerminated]
    public string TypeName { get; private set; }
  }
}