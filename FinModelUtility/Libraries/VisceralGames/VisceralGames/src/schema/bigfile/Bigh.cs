using schema.binary;
using schema.binary.attributes;

namespace visceral.schema.bigfile;

/// <summary>
///   Shamelessly stolen from:
///   https://github.com/gibbed/Gibbed.Visceral/blob/master/projects/Gibbed.Visceral.FileFormats/BigFile.cs
/// </summary>
[BinarySchema]
[Magic("BIGH")]
[Endianness(Endianness.BigEndian)]
public partial class Bigh : IBinaryConvertible {
  [WSizeOfStream]
  public uint TotalFileSize { get; set; }

  [WElementCountOf(nameof(EntryInfos))]
  private uint entryCount_;
  public uint HeaderSize { get; set; }

  [RElementCount(nameof(entryCount_))]
  public BighEntryInfo[] EntryInfos { get; set; }
}

[BinarySchema]
public sealed partial class BighEntryInfo : IBinaryConvertible<BighEntryInfo> {
  public uint Offset { get; init; }
  public uint Size { get; init; }
  public uint NameHash { get; init; }
}