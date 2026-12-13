using System;
using System.Linq;

using fin.schema.data;
using fin.schema.matrix;

using schema.binary;
using schema.binary.attributes;


namespace jsystem.schema.j3dgraph.bmd.evp1;

[BinarySchema]
[BasePositionScope]
[Endianness(Endianness.BigEndian)]
public partial class Evp1 : IBinaryConvertible {
  private readonly AutoStringMagicUInt32SizedSection<Evp1Data> impl_ =
      new("EVP1") {TweakReadSize = -8};

  [Ignore]
  public Evp1Data Data => this.impl_.Data;
}

[BinarySchema]
public sealed partial class Evp1Data : IBinaryConvertible {
  [WElementCountOf(nameof(envelopeSizes_))]
  private ushort envelopeCount_;
  private readonly ushort padding_ = ushort.MaxValue;

  [WPointerToOrNull(nameof(envelopeSizes_))]
  private uint envelopeSizeOffset_;

  [WPointerToOrNull(nameof(envelopeIndices_))]
  private uint envelopeIndicesOffset_;

  [WPointerToOrNull(nameof(envelopeWeights_))]
  private uint envelopeWeightsOffset_;

  [WPointerToOrNull(nameof(inverseBindMatrices_))]
  private uint inverseBindMatricesOffset_;

  [RElementCount(nameof(envelopeCount_))]
  [RAtPointerOrNull(nameof(envelopeSizeOffset_))]
  private byte[]? envelopeSizes_;

  [Ignore]
  private int TotalEnvelopeSize => this.envelopeSizes_?.Sum(i => i) ?? 0;

  [RAtPointerOrNull(nameof(envelopeIndicesOffset_))]
  [RElementCount(nameof(TotalEnvelopeSize))]
  private ushort[]? envelopeIndices_;

  [RAtPointerOrNull(nameof(envelopeWeightsOffset_))]
  [RElementCount(nameof(TotalEnvelopeSize))]
  private float[]? envelopeWeights_;

  [Ignore]
  private int MaxInverseBindMatrixIndex =>
      (this.envelopeIndices_?.Length ?? 0) > 0
          ? this.envelopeIndices_!.Max() + 1
          : 0;

  [RAtPointerOrNull(nameof(inverseBindMatricesOffset_))]
  [RElementCount(nameof(MaxInverseBindMatrixIndex))]
  private Matrix3x4f[]? inverseBindMatrices_;

  [Ignore]
  public Matrix3x4f[] InverseBindMatrices => this.inverseBindMatrices_ ?? [];

  [Ignore]
  private MultiMatrix[]? weightedIndices_;

  [Ignore]
  public MultiMatrix[] WeightedIndices
    => this.weightedIndices_ ??= this.BuildWeightedIndices_();

  private MultiMatrix[] BuildWeightedIndices_() {
    var weightedIndices = new MultiMatrix[this.envelopeCount_];

    var envelopeI = 0;
    for (var i = 0; i < this.envelopeCount_; ++i) {
      var envelopeSize = this.envelopeSizes_![i];

      weightedIndices[i] = new MultiMatrix {
          Indices = this.envelopeIndices_.AsSpan()
                        .Slice(envelopeI, envelopeSize)
                        .ToArray(),
          Weights = this.envelopeWeights_.AsSpan()
                        .Slice(envelopeI, envelopeSize)
                        .ToArray(),
      };

      envelopeI += envelopeSize;
    }

    return weightedIndices;
  }

  public sealed class MultiMatrix {
    public ushort[] Indices { get; init; }
    public float[] Weights { get; init; }
  }
}