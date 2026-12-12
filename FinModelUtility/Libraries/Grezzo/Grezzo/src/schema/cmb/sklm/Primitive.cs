using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.cmb.sklm;

[BinarySchema]
[Magic("prm ")]
public sealed partial class Primitive : IBinaryDeserializable {
  public uint chunkSize;

  [IntegerFormat(SchemaIntegerType.UInt32)]
  public bool isVisible;

  // Other modes don't exist in OoT3D's shader so we'd never know
  public PrimitiveMode primitiveMode;
  public DataType dataType;
  public ushort indicesCount;

  [Ignore]
  public uint[] indices;

  public ushort offset { get; set; }
}