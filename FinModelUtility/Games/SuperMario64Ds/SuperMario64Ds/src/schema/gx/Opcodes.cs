using System.Numerics;

using schema.binary;
using schema.binary.attributes;

namespace sm64ds.schema.gx;

/// <summary>
///   Shamelessly stolen from:
///   https://github.com/Arisotura/SM64DSe/blob/master/SM64DSFormats/BMD.cs
/// </summary>
public interface IOpcode : IBinaryDeserializable {
  OpcodeType Type { get; }
}

[BinarySchema]
public sealed partial class NoopOpcode : IOpcode, IBinaryConvertible {
  [Ignore]
  public OpcodeType Type => OpcodeType.NOOP;
}

[BinarySchema]
[FixedSize(nameof(ByteLength_))]
public sealed partial class UnhandledOpcode : IOpcode {
  public UnhandledOpcode() { }

  public UnhandledOpcode(OpcodeType type) {
    this.Type = type;
  }

  [SwitchTag]
  public OpcodeType Type { get; set; }

  [Ignore]
  private uint ByteLength_ => (uint) this.Type.GetLength();
}

[BinarySchema]
public sealed partial class MatrixRestoreOpcode : IOpcode, IBinaryConvertible {
  [Ignore]
  public OpcodeType Type => OpcodeType.MATRIX_RESTORE;

  private MatrixRestoreBits_ bits_;

  [Ignore]
  public byte TransformId => this.bits_.TransformId;

  [BitFieldSchema<uint>(AllowUnusedBits = true)]
  private partial struct MatrixRestoreBits_ : IBinaryConvertible {
    [Bits(5)]
    public partial byte TransformId { get; set; }
  }
}

[BinarySchema]
public sealed partial class ColorOpcode : IOpcode, IBinaryConvertible {
  [Ignore]
  public OpcodeType Type => OpcodeType.COLOR;

  private ColorBits_ bits_;

  [Ignore]
  public Vector3 Color
    => new Vector3(this.bits_.R << 3, this.bits_.G << 3, this.bits_.B << 3) /
       255f;

  [BitFieldSchema<uint>(AllowUnusedBits = true)]
  private partial struct ColorBits_ : IBinaryConvertible {
    [Bits(5)]
    public partial byte R { get; set; }

    [Bits(5)]
    public partial byte G { get; set; }

    [Bits(5)]
    public partial byte B { get; set; }
  }
}

[BinarySchema]
public sealed partial class NormalOpcode : IOpcode, IBinaryConvertible {
  [Ignore]
  public OpcodeType Type => OpcodeType.NORMAL;

  private NormalBits_ bits_;

  [Ignore]
  public Vector3 Normal => new(this.bits_.X, this.bits_.Y, this.bits_.Z);

  [BitFieldSchema<uint>(AllowUnusedBits = true)]
  private partial struct NormalBits_ : IBinaryConvertible {
    [Bits(10)]
    [FixedPoint(1, 0, 9)]
    public partial float X { get; set; }

    [Bits(10)]
    [FixedPoint(1, 0, 9)]
    public partial float Y { get; set; }

    [Bits(10)]
    [FixedPoint(1, 0, 9)]
    public partial float Z { get; set; }
  }
}

[BinarySchema]
public sealed partial class TexCoordOpcode : IOpcode, IBinaryConvertible {
  [Ignore]
  public OpcodeType Type => OpcodeType.TEXCOORD;

  [FixedPoint(1, 11, 4)]
  private float s_;

  [FixedPoint(1, 11, 4)]
  private float t_;

  [Ignore]
  public Vector2 TexCoord => new(this.s_, this.t_);
}

public interface IVertexOpcode : IOpcode {
  float? X { get; }
  float? Y { get; }
  float? Z { get; }
}

[BinarySchema]
public sealed partial class Vertex0x23Opcode : IVertexOpcode, IBinaryConvertible {
  [Ignore]
  public OpcodeType Type => OpcodeType.VERTEX_0x23;

  [FixedPoint(1, 3, 12)]
  private float x_;

  [FixedPoint(1, 3, 12)]
  private float y_;

  [FixedPoint(1, 3, 12)]
  private float z_;

  private ushort padding_;

  [Ignore]
  public float? X => this.x_;

  [Ignore]
  public float? Y => this.y_;

  [Ignore]
  public float? Z => this.z_;
}

[BinarySchema]
public sealed partial class Vertex0x24Opcode : IVertexOpcode, IBinaryConvertible {
  [Ignore]
  public OpcodeType Type => OpcodeType.VERTEX_0x24;

  private Vertex0x24Bits_ bits_;

  [Ignore]
  public float? X => this.bits_.X;

  [Ignore]
  public float? Y => this.bits_.Y;

  [Ignore]
  public float? Z => this.bits_.Z;

  [BitFieldSchema<uint>(AllowUnusedBits = true)]
  private partial struct Vertex0x24Bits_ : IBinaryConvertible {
    [Bits(10)]
    [FixedPoint(1, 3, 6)]
    public partial float X { get; set; }

    [Bits(10)]
    [FixedPoint(1, 3, 6)]
    public partial float Y { get; set; }

    [Bits(10)]
    [FixedPoint(1, 3, 6)]
    public partial float Z { get; set; }
  }
}

[BinarySchema]
public sealed partial class Vertex0x25Opcode : IVertexOpcode, IBinaryConvertible {
  [Ignore]
  public OpcodeType Type => OpcodeType.VERTEX_0x25;

  [FixedPoint(1, 3, 12)]
  private float x_;

  [FixedPoint(1, 3, 12)]
  private float y_;

  [Ignore]
  public float? X => this.x_;

  [Ignore]
  public float? Y => this.y_;

  [Ignore]
  public float? Z => null;
}

[BinarySchema]
public sealed partial class Vertex0x26Opcode : IVertexOpcode, IBinaryConvertible {
  [Ignore]
  public OpcodeType Type => OpcodeType.VERTEX_0x26;

  [FixedPoint(1, 3, 12)]
  private float x_;

  [FixedPoint(1, 3, 12)]
  private float z_;

  [Ignore]
  public float? X => this.x_;

  [Ignore]
  public float? Y => null;

  [Ignore]
  public float? Z => this.z_;
}

[BinarySchema]
public sealed partial class Vertex0x27Opcode : IVertexOpcode, IBinaryConvertible {
  [Ignore]
  public OpcodeType Type => OpcodeType.VERTEX_0x27;

  [FixedPoint(1, 3, 12)]
  private float y_;

  [FixedPoint(1, 3, 12)]
  private float z_;

  [Ignore]
  public float? X => null;

  [Ignore]
  public float? Y => this.y_;

  [Ignore]
  public float? Z => this.z_;
}

[BinarySchema]
public sealed partial class Vertex0x28Opcode : IOpcode, IBinaryConvertible {
  [Ignore]
  public OpcodeType Type => OpcodeType.VERTEX_0x28;

  private Vertex0x28Bits_ bits_;

  [Ignore]
  public Vector3 DeltaPosition
    => new Vector3(this.bits_.X, this.bits_.Y, this.bits_.Z) / 8f;

  [BitFieldSchema<uint>(AllowUnusedBits = true)]
  private partial struct Vertex0x28Bits_ : IBinaryConvertible {
    [Bits(10)]
    [FixedPoint(1, 0, 9)]
    public partial float X { get; set; }

    [Bits(10)]
    [FixedPoint(1, 0, 9)]
    public partial float Y { get; set; }

    [Bits(10)]
    [FixedPoint(1, 0, 9)]
    public partial float Z { get; set; }
  }
}

[BinarySchema]
public sealed partial class BeginVertexListOpcode : IOpcode, IBinaryConvertible {
  [Ignore]
  public OpcodeType Type => OpcodeType.BEGIN_VERTEX_LIST;

  private BeginVertexListBits_ bits_;

  [Ignore]
  public PolygonType PolygonType => this.bits_.PolygonType;

  [BitFieldSchema<uint>(AllowUnusedBits = true)]
  private partial struct BeginVertexListBits_ : IBinaryConvertible {
    [Bits(2)]
    public partial PolygonType PolygonType { get; set; }
  }
}

[BinarySchema]
public sealed partial class EndVertexListOpcode : IOpcode, IBinaryConvertible {
  [Ignore]
  public OpcodeType Type => OpcodeType.END_VERTEX_LIST;
}