using schema.binary;
using schema.binary.attributes;


namespace jsystem.schema.j3dgraph.btk;

/// <summary>
///   BTK files define SRT animations for texture, i.e.
///   scale/rotation/translation.
///
///   https://wiki.cloudmodding.com/tww/BTK
/// </summary>
[Endianness(Endianness.BigEndian)]
[BinarySchema]
[Magic("J3D1btk1")]
public sealed partial class Btk : IBinaryConvertible {
  [WSizeOfStream]
  private uint fileSize_;

  private readonly uint padding1_ = 1;

  private readonly string magic2_ = "SVR1";

  private readonly uint padding2_ = uint.MaxValue;
  private readonly uint padding3_ = uint.MaxValue;
  private readonly uint padding4_ = uint.MaxValue;

  public Ttk1 Ttk1 { get; } = new();
}

[BinarySchema]
[Magic("TTK1")]
public sealed partial class Ttk1 : IBinaryConvertible {
}