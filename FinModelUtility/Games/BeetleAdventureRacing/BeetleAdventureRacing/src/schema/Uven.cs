using fin.schema.color;

using schema.binary;
using schema.binary.attributes;

namespace bar.schema;

/// <summary>
///   "ENvironment"
/// 
///   Shamelessly stolen from:
///   https://github.com/magcius/noclip.website/blob/main/src/BeetleAdventureRacing/ParsedFiles/UVEN.ts
/// </summary>
[BinarySchema]
public sealed partial class Uven : IBinaryDeserializable {
  public Rgb24 ClearColor { get; set; }
  public Rgb24 FogColor { get; set; }

  [ElementCount(40)]
  public byte[] Unk0 { get; set; }

  [IntegerFormat(IntegerType.Byte)]
  public bool ShouldClearScreen { get; set; }

  [ElementCount(5)]
  public byte[] Unk1 { get; set; }

  private byte UvmdCount { get; set; }

  [ElementCount(43)]
  public byte[] Unk2 { get; set; }

  [RElementCount(nameof(UvmdCount))]
  public UvmdTuple[] Uvmds { get; set; }
}

[Flags]
public enum UvenModelFlags : byte {
  ENABLE_DEPTH_TEST = 1 << 0,
  UNK_1 = 1 << 1,
  ENABLE_FOG = 1 << 2,
  ATTACH_TO_CAMERA_XY = 1 << 3,
  DISABLE_TEX_GEN = 1 << 4,
}

[BinarySchema]
public sealed partial class UvmdTuple : IBinaryDeserializable {
  public ushort UvmdIndex { get; set; }
  public UvenModelFlags Flags { get; set; }
}