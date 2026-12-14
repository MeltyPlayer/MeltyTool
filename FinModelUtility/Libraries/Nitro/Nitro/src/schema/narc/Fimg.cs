using schema.binary;
using schema.binary.attributes;

namespace nitro.schema.narc;

/// <summary>
///   Shamelessly stolen from:
///   https://github.com/nickworonekin/narchive/blob/master/src/Narchive/Formats/NarcArchive.cs
/// </summary>
[BinarySchema]
[Magic("FIMG")]
public sealed partial class Fimg : IBinaryConvertible {
  [ScopedSize<uint>]
  public FimgData Data { get; } = new();
}

[BinarySchema]
public sealed partial class FimgData : IBinaryConvertible {
  [RPosition]
  public long Offset { get; private set; }
}