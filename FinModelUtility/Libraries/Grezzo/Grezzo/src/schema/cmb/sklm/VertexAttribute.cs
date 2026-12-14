using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.cmb.sklm;

[BinarySchema]
public sealed partial class VertexAttribute : IBinaryConvertible {
  public uint Start { get; private set; }
  public float Scale { get; private set; } 

  [IntegerFormat<ushort>]
  public DataType DataType { get; private set; }
    
  [IntegerFormat<ushort>]
  public VertexAttributeMode Mode { get; private set; }

  public float[] Constants { get; } = new float[4];
}