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

  [IntegerFormat(IntegerType.UInt32)]
  public bool isVisible;

  // Other modes don't exist in OoT3D's shader so we'd never know
  public PrimitiveMode primitiveMode;
  public DataType dataType;

  [WElementCountOf(nameof(indices))]
  private ushort indicesCount_;

  [Ignore]
  private ushort offset_;

  [Ignore]
  private WriterLabel indicesLabel_;

  [Ignore]
  public uint[] indices { get; set; } = [];

  [RLogic]
  private void ReadOffsetAndIndices_(IBinaryReader br) {
    this.offset_ = br.ReadUInt16();

    br.ScopedReadAt(
        this.header_.faceIndicesOffset + 2L * this.offset_,
        () => {
          this.indices = new uint[this.indicesCount_];
          switch (this.dataType) {
            case DataType.UByte: {
              for (var i = 0; i < this.indicesCount_; ++i) {
                this.indices[i] = br.ReadByte();
              }

              break;
            }
            case DataType.UShort: {
              for (var i = 0; i < this.indicesCount_; ++i) {
                this.indices[i] = br.ReadUInt16();
              }

              break;
            }
            default: {
              throw new NotImplementedException();
            }
          }
        });
  }

  [WLogic]
  private void WriteOffsetAndIndices_(IBinaryWriter bw) {
    this.indicesLabel_ = bw.CreateLabel();
    bw.WritePointerToLabelRelativeToQueue(
        IntegerType.UInt16,
        this.indicesLabel_,
        "faceIndices",
        bytesPerUnit: 2);

    bw.DeferToQueue(
        "faceIndices",
        bw2 => {
          bw2.Align(2);
          bw2.MarkLabel(this.indicesLabel_);
          switch (this.dataType) {
            case DataType.UByte: {
              foreach (var index in this.indices) {
                bw2.WriteByte((byte) index);
              }

              break;
            }
            case DataType.UShort: {
              foreach (var index in this.indices) {
                bw2.WriteUInt16((ushort) index);
              }

              break;
            }
            default: {
              throw new NotImplementedException();
            }
          }
        });
  }
}