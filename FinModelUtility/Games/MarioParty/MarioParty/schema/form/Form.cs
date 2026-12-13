using System.Collections.Generic;

using schema.binary;
using schema.binary.attributes;

namespace mp64.schema.form;

/// <summary>
///   Shamelessly stolen from:
///   https://github.com/PartyPlanner64/PartyPlanner64/blob/980d043217823d0e5901ee93d3a50e36f728db10/packages/lib/models/FORM.ts
/// </summary>
[BinarySchema]
[ChunkLoop(Align = 2)]
public sealed partial class Form : IBinaryDeserializable {
  private readonly string magic_ = "FORM";

  private uint fileSize_;

  private readonly string formType_ = "HBIN";

  [Chunk("MODE")]
  public HbinmodeData? Mode { get; set; }

  [Chunk("ATR1")]
  public Atr1Data? Atr1 { get; set; }

  [Chunk("BMP1")]
  public List<Bmp1Data> Bmp1s { get; } = [];

  [Chunk("COL1")]
  public Col1Data? Col1 { get; set; }

  [Chunk("FAC1")]
  public Fac1Data? Fac1 { get; set; }

  [Chunk("MAP1")]
  public NoopData? Map1 { get; set; }

  [Chunk("MAT1")]
  public Mat1Data? Mat1 { get; set; }

  [Chunk("MTN1")]
  public NoopData? Mtn1 { get; set; }

  [Chunk("OBJ1")]
  public Obj1Data? Obj1 { get; set; }

  [Chunk("PAL1")]
  public List<Pal1Data> Pal1s { get; } = [];

  [Chunk("SKL1")]
  public List<Skl1Data> Skl1s { get; } = [];

  [Chunk("STRG")]
  public StrgData? Strg { get; set; }

  [Chunk("VTX1")]
  public Vtx1Data? Vtx1 { get; set; }
}