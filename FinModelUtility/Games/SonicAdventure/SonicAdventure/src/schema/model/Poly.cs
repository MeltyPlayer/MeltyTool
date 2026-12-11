using schema.binary;
using schema.binary.attributes;

namespace sonicadventure.schema.model;

public interface IPoly : IBinaryConvertible;

[BinarySchema]
public sealed partial class TrianglesPoly : IPoly {
  [ElementCount(3)]
  public ushort[] VertexIndices { get; private set; }
}

[BinarySchema]
public sealed partial class QuadsPoly : IPoly {
  [ElementCount(4)]
  public ushort[] VertexIndices { get; private set; }
}

[BinarySchema]
public sealed partial class TriangleStripPoly : IPoly {
  [WElementCountOf(nameof(VertexIndices))]
  public byte NumStrips { get; private set; }

  public byte Direction { get; set; }

  [RElementCount(nameof(NumStrips))]
  public ushort[] VertexIndices { get; set; }
}