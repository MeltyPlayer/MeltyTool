using System.Numerics;

using fin.schema.vector;

using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.cmb.mats;

[BinarySchema]
public sealed partial record TexCoords : IBinaryDeserializable {
  public byte coordinateIndex { get; private set; }
  public byte referenceCameraIndex { get; private set; }

  [IntegerFormat(SchemaIntegerType.Byte)]
  public TextureMappingType mappingMethod { get; private set; }

  [IntegerFormat(SchemaIntegerType.Byte)]
  public TextureMatrixMode matrixMode { get; private set; }

  public Vector2 scale { get; set; }
  public Vector2 translation { get; set;} 
  public float rotation { get; private set; }
}