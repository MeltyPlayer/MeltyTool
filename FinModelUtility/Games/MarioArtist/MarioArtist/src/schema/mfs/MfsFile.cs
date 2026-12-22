using schema.binary;
using schema.binary.attributes;

namespace marioartist.schema.mfs;

/// <summary>
///   Shamelessly stolen from:
///   https://github.com/LuigiBlood/mfs_manager/blob/master/mfs_library/MFS/MFSDef.cs#L107
/// </summary>
[BinarySchema]
public sealed partial class MfsFile : IBinaryDeserializable, IMfsEntry {
  public MfsEntryFlags Flags { get; set; }
  public ushort ParentDirectoryIndex { get; set; }

  [BinaryConverter<SjisUtil.Sjis2Converter>]
  public string CompanyCode { get; set; }

  [BinaryConverter<SjisUtil.Sjis4Converter>]
  public string GameCode { get; set; }

  public ushort FatEntry { get; set; }

  public uint Size { get; set; }

  [BinaryConverter<SjisUtil.Sjis20Converter>]
  public string Name { get; set; }

  [BinaryConverter<SjisUtil.Sjis5Converter>]
  public string Ext { get; set; }

  public byte CopyNb { get; set; }

  public byte Renewal { get; set; }
  public byte Unk3 { get; set; }

  public MfsDate Date { get; } = new();
}