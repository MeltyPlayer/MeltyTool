using System;
using System.Numerics;

using schema.binary;
using schema.binary.attributes;

namespace level5.schema;

/// <summary>
///   Billboard mode encoded in bits 0..1 of <see cref="Mbn.Flags"/>.
/// </summary>
public enum MbnBillboardMode {
  None = 0,
  FullCameraFacing = 1,
  AxisConstrained = 2,
}

[Flags]
public enum MbnBoneFlags : int {
  None = 0,
  BillboardBit0 = 1 << 0,
  BillboardBit1 = 1 << 1,
  UnknownBit2 = 1 << 2,
  UnknownBit3 = 1 << 3,
  UnknownBit4 = 1 << 4,
}

[BinarySchema]
public sealed partial class Mbn : IBinaryConvertible {
  public uint Id { get; private set; }

  public uint ParentId { get; private set; }

  /// <summary>
  ///   Bone flags bitfield (+0x08). Bits 0..1 encode
  ///   <see cref="BillboardMode"/> (checked at ELF 0x00193abc and 0x002410ac).
  /// </summary>
  [IntegerFormat(IntegerType.Int32)]
  public MbnBoneFlags Flags { get; private set; }

  [Ignore]
  public MbnBillboardMode BillboardMode
    => (MbnBillboardMode) ((int) this.Flags & 0x3);

  public Vector3 Position { get; private set; }

  public float[] RotationMatrix3 { get; } = new float[9];

  public Vector3 Scale { get; private set; }

  /// <summary>
  ///   3x4 row-major inverse bind transform at +0x48..+0x77, multiplied by the
  ///   animated world transform to compute skinning matrices.
  /// </summary>
  public float[] InverseBindMatrix3x4 { get; } = new float[12];

  /// <summary>
  ///   3x4 row-major world-space bind transform (<c>[WorldRot3x3 | WorldPos]</c>)
  ///   at +0x78..+0xA7.
  /// </summary>
  public float[] WorldBindMatrix3x4 { get; } = new float[12];

  public override string ToString() => $"{this.Id}";
}