using fin.util.strings;

using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.cmb.sklm;

[BinarySchema]
public sealed partial class Primitive : IBinaryDeserializable {
  private readonly string magic_ = "prm" + AsciiUtil.GetChar(0x20);
  public uint chunkSize;

  [IntegerFormat(SchemaIntegerType.UINT32)]
  public bool isVisible;

  // Other modes don't exist in OoT3D's shader so we'd never know
  public PrimitiveMode primitiveMode;
  public DataType dataType;
  public ushort indicesCount;

  [Ignore]
  public uint[] indices;

  public ushort offset { get; set; }
}