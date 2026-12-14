using schema.binary;
using schema.binary.attributes;


namespace grezzo.schema.shpa;

[BinarySchema]
[Magic("idxs")]
[BasePositionScope]
[AlignEnd(0x4)]
public partial class Idxs : IBinaryConvertible {
  [InjectFromContext]
  public Shpa Parent { get; set; } = null!;

  [WSizeOfBasePositionScope]
  private uint chunkSize_;

  /// <summary>
  ///   The corresponding indices in the original model to update?
  /// </summary>
  [RElementCount(nameof(Parent.IdxsCount))]
  public ushort[] Indices { get; private set; } = [];
}