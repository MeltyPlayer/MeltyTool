using fin.math.xyz;

using schema.binary;
using schema.binary.attributes;

namespace sm64ds.schema;

[BinarySchema]
public partial struct EulerDegreesVector3 : IBinaryConvertible, IXyz {
  [BinaryConverter<EulerDegreeAngleConverter>]
  public float X { get; set; }

  [BinaryConverter<EulerDegreeAngleConverter>]
  public float Y { get; set; }

  [BinaryConverter<EulerDegreeAngleConverter>]
  public float Z { get; set; }

  public readonly struct EulerDegreeAngleConverter : IBinaryConverter<float> {
    public float Read(IBinaryReader br)
      => br.ReadInt16() * 90f / 0x0400;

    public void Write(IBinaryWriter bw, float value)
      => bw.WriteInt16((short) (value / 90 * 0x0400));
  }
}