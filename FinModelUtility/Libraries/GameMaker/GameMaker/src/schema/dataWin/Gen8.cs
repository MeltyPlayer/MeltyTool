using schema.binary.attributes;
using schema.binary;

namespace gm.schema.dataWin;

/// <summary>
///   Shamelessly stolen from:
///   https://github.com/puggsoy/GMS-Explorer/blob/master/GMS%20Explorer/Chunks/GEN8.cs#L10
/// </summary>
[BinarySchema]
public sealed partial class Gen8 : IBinaryDeserializable {
  [IntegerFormat(SchemaIntegerType.Byte)]
  public bool Debug { get; set; }

  [IntegerFormat(SchemaIntegerType.UInt24)]
  public uint Unk0 { get; set; }

  private uint filenameOffset_;

  [NullTerminated]
  [RAtPointer(nameof(filenameOffset_))]
  public string FileName { get; set; }

  [ElementCount(12)]
  public byte[] Unk1 { get; set; }

  public uint GameId { get; }

  private uint nameOffset_;

  [NullTerminated]
  [RAtPointer(nameof(filenameOffset_))]
  public string Name { get; set; }

  public uint MajorVersion { get; set; }
  public uint MinorVersion { get; set; }
  public uint ReleaseVersion { get; set; }
  public uint BuildVersion { get; set; }

  [ElementCount(40)]
  public byte[] Unk2 { get; set; }

  private uint displayNameOffset_;

  [NullTerminated]
  [RAtPointer(nameof(displayNameOffset_))]
  public string DisplayName { get; set; }

  [ElementCount(20)]
  public byte[] Unk3 { get; set; }

  public uint SteamAppId { get; set; }
}