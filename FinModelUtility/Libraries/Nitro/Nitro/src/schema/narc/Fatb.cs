using schema.binary;
using schema.binary.attributes;

namespace nitro.schema.narc;

/// <summary>
///   Shamelessly stolen from:
///   https://github.com/nickworonekin/narchive/blob/master/src/Narchive/Formats/NarcArchive.cs
/// </summary>
[BinarySchema]
[Magic("FATB")]
public sealed partial class Fatb : IBinaryConvertible {
  [ScopedSize<uint>]
  public FatbData Data { get; } = new();
}

[BinarySchema]
public sealed partial class FatbData : IBinaryConvertible {
  [ElementCount(IntegerType.UInt32)]
  public FatbEntry[] Entries { get; set; }
}

[BinarySchema]
public sealed partial class FatbEntry : IBinaryConvertible {
  public uint Offset { get; set; }
  public uint Length { get; set; }
}