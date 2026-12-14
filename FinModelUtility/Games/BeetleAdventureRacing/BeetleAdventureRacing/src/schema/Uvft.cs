using schema.binary;
using schema.binary.attributes;

namespace bar.schema;

/// <summary>
///   "File Table"
/// </summary>
[BinarySchema]
[Magic("UVFT")]
public sealed partial class Uvft : IBinaryConvertible {
  [RUntilEof]
  public UvtfFileType[] FileTypes { get; set; }
}

/// <summary>
///   "File Table"
/// </summary>
[BinarySchema]
public sealed partial class UvtfFileType : IBinaryConvertible {
  [CharCount(4)]
  public string Type { get; private set; }

  [ScopedSize<uint>]
  [RUntilEof]
  public int[] Offsets { get; private set; }
}