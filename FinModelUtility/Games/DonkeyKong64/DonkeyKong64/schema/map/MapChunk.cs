using schema.binary;

namespace dk64.schema.map;

/// <summary>
///   Shamelessly stolen from:
///   https://github.com/magcius/noclip.website/blob/main/src/DonkeyKong64/scenes.ts#L544
/// </summary>
[BinarySchema]
public sealed partial class MapChunk : IBinaryConvertible {
  public int X { get; set; }
  public int Y { get; set; }
  public uint Unk0 { get; set; }

  public (int Offset, int Size)[] DlTable { get; } = new (int, int)[4];

  public (int Offset, int Size) VertexOffsetAndSize { get; set; }
}