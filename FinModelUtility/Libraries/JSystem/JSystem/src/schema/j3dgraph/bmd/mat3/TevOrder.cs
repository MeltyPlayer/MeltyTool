using gx;

using schema.binary;
using schema.binary.attributes;


namespace jsystem.schema.j3dgraph.bmd.mat3;

[BinarySchema]
[PadEnd(1, FillByte = 0xFF)]
public sealed partial class TevOrder : IBinaryConvertible {
  public GxTexCoord TexCoordId { get; set; }
  public GxTexMap TexMap { get; set; }
  public GxColorChannel ColorChannelId { get; set; }
}