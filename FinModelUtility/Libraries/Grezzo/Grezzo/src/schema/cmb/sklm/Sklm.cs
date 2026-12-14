using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.cmb.sklm;

[BinarySchema]
[Magic("sklm")]
public sealed partial class Sklm : IBinaryConvertible {
  public uint chunkSize;

  public uint mshOffset;
  public uint shpOffset;

  public readonly Mshs mshs = new();
  public readonly Shp shapes = new();
}