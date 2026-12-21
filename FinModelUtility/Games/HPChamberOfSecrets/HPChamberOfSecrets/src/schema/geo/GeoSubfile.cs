using schema.binary;
using schema.binary.attributes;

namespace hpcos.schema.geo;

/// <summary>
///   Describes a section of the accompanying GDT file. The first subfile is
///   the GEO itself, the rest are stored in the GDT.
/// </summary>
[BinarySchema]
[FixedSize(SIZE)]
public sealed partial class GeoSubfile : IBinaryDeserializable {
  public const int SIZE = 0x4c;

  [SkipToPosition(0x1c)]
  public int GdtOffset { get; private set; }
}
