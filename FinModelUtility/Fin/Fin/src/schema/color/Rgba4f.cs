using fin.color;

using schema.binary;
using schema.binary.attributes;

namespace fin.schema.color;

[BinarySchema]
public sealed partial class Rgba4f : IColor, IBinaryConvertible {
  public float Rf { get; set; }
  public float Gf { get; set; }
  public float Bf { get; set; }
  public float Af { get; set; }

  [Ignore]
  public byte Rb => (byte) (this.Rf * 255);

  [Ignore]
  public byte Gb => (byte) (this.Gf * 255);

  [Ignore]
  public byte Bb => (byte) (this.Bf * 255);

  [Ignore]
  public byte Ab => (byte) (this.Af * 255);

  public override int GetHashCode() => this.ToBgraInt();

  public override bool Equals(object? obj) {
    if (obj is IColor otherGeneric) {
      return this.GetHashCode() == otherGeneric.GetHashCode();
    }

    return false;
  }
}