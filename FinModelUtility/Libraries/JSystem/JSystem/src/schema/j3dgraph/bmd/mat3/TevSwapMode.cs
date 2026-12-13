using gx;

using schema.binary;
using schema.binary.attributes;


namespace jsystem.schema.j3dgraph.bmd.mat3;

[BinarySchema]
[PadEnd(2, FillByte = 0xFF)]
public sealed partial class TevSwapMode : ITevSwapMode, IBinaryConvertible {
  public SwapTableId RasSel { get; set; }
  public SwapTableId TexSel { get; set; }
}