using schema.binary;
using schema.binary.attributes;

namespace sonicadventure.schema.model;

public interface IPoly : IBinaryConvertible;

[BinarySchema]
public sealed partial class TrianglesPoly : IPoly {
  [SequenceLength(3)]
  public ushort[] VertexIndices { get; private set; }
}

[BinarySchema]
public sealed partial class QuadsPoly : IPoly {
  [SequenceLength(4)]
  public ushort[] VertexIndices { get; private set; }
}

[BinarySchema]
public sealed partial class TriangleStripPoly : IPoly {
  [WLengthOfSequence(nameof(VertexIndices))]
  public byte NumStrips { get; private set; }

  public byte Direction { get; set; }

  [RSequenceLength(nameof(NumStrips))]
  public ushort[] VertexIndices { get; set; }
}