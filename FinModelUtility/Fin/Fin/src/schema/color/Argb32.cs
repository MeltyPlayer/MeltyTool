using fin.color;

using schema.binary;
using schema.binary.attributes;

namespace fin.schema.color;

[BinarySchema]
public partial struct Argb32 : IColor, IBinaryConvertible {
  public byte Ab { get; private set; }
  public byte Rb { get; private set; }
  public byte Gb { get; private set; }
  public byte Bb { get; private set; }

  [Ignore]
  public float Rf => this.Rb / 255f;

  [Ignore]
  public float Gf => this.Gb / 255f;

  [Ignore]
  public float Bf => this.Bb / 255f;

  [Ignore]
  public float Af => this.Ab / 255f;

  public override string ToString() => $"argb({this.Af}, {this.Rf}, {this.Gf}, {this.Bf})";

  public override int GetHashCode() => this.ToBgraInt();

  public override bool Equals(object? obj) {
    if (obj is IColor otherGeneric) {
      return this.GetHashCode() == otherGeneric.GetHashCode();
    }

    return false;
  }
}