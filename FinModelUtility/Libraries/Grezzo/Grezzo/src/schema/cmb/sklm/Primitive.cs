using System;

using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.cmb.sklm;

[BinarySchema]
[Magic("prm ")]
public sealed partial class Primitive : IBinaryConvertible {
  [InjectFromContext]
  private CmbHeader header_ { get; set; }

  public uint chunkSize;

  [IntegerFormat<uint>]
  public bool isVisible;

  // Other modes don't exist in OoT3D's shader so we'd never know
  public PrimitiveMode primitiveMode;
  public DataType dataType;

  [Ignore]
  private IntegerType IndexWidth_ => this.dataType switch {
      DataType.UByte  => IntegerType.Byte,
      DataType.UShort => IntegerType.UInt16,
      _               => throw new NotImplementedException(),
  };

  [WElementCountOf(nameof(indices))]
  private ushort indicesCount_;

  [WPointerTo(nameof(indices), BaseDeferred = "faceIndices", BytesPerUnit = 2)]
  private ushort offset_;

  [RAtPointer(nameof(offset_), Base = nameof(header_.faceIndicesOffset), BytesPerUnit = 2)]
  [WDeferTo("faceIndices")]
  [AlignStart(2)]
  [RElementCount(nameof(indicesCount_))]
  [IntegerFormat(nameof(IndexWidth_))]
  public uint[] indices { get; set; } = [];
}