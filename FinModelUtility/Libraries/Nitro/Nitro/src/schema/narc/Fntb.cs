using schema.binary;
using schema.binary.attributes;

namespace nitro.schema.narc;

/// <summary>
///   Shamelessly stolen from:
///   https://github.com/nickworonekin/narchive/blob/master/src/Narchive/Formats/NarcArchive.cs
/// </summary>
[BinarySchema]
[Magic("FNTB")]
public sealed partial class Fntb : IBinaryConvertible {
  [ScopedSize<uint>]
  public FntbData Data { get; } = new();
}

// TODO: Handle when FNTB has no names
[BinarySchema]
public sealed partial class FntbData : IBinaryConvertible {
  public uint RootNameEntryOffset { get; set; }
  public uint RootFirstFileIndex { get; set; }
  public uint RootFirstFileInde { get; set; }
}