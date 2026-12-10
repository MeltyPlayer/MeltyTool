using fin.schema.data;

using schema.binary;
using schema.binary.attributes;

namespace bar.schema;

/// <summary>
///   "File Table"
/// </summary>
[BinarySchema]
public sealed partial class Uvft : IBinaryConvertible {
  private readonly string magic_ = "UVFT";

  [RUntilEof]
  public UvtfFileType[] FileTypes { get; set; }
}

/// <summary>
///   "File Table"
/// </summary>
[BinarySchema]
public sealed partial class UvtfFileType : IBinaryConvertible {
  private readonly AutoThruUnknownStringMagicUInt32SizedSection<UvtfOffsets>
      impl_ = new();

  [Ignore]
  public string Type => this.impl_.Magic;

  [Ignore]
  public int[] Offsets => this.impl_.Data.Offsets;
}

/// <summary>
///   "File Table"
/// </summary>
[BinarySchema]
public sealed partial class UvtfOffsets : IBinaryConvertible {
  [RUntilEof]
  public int[] Offsets { get; set; }
}