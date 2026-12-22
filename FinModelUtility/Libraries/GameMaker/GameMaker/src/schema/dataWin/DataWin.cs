using gm.schema.dataWin.chunk.sprt;
using gm.schema.dataWin.chunk.txtr;

using schema.binary;
using schema.binary.attributes;

namespace gm.schema.dataWin;

[BinarySchema]
[Magic("FORM")]
public sealed partial class DataWin : IBinaryDeserializable {
  private uint formSize_;

  [RScopedSize(nameof(formSize_))]
  private DataWinBody_ Body { get; } = new();

  [Ignore]
  public Gen8 Gen8 => this.Body.Gen8!;

  [Ignore]
  public Sprt Sprt => this.Body.Sprt!;

  [Ignore]
  public Txtr Txtr => this.Body.Txtr!;

  [BinarySchema]
  [Chunks(typeof(string), SizeType = IntegerType.UInt32, TagCharCount = 4)]
  private sealed partial class DataWinBody_ : IBinaryDeserializable {
    [ChunkCase("GEN8")]
    public Gen8? Gen8 { get; set; }

    [ChunkCase("SPRT")]
    public Sprt? Sprt { get; set; }

    [ChunkCase("TXTR")]
    public Txtr? Txtr { get; set; }
  }
}