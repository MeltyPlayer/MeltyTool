using fin.schema;

using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.cmb.luts;

/// <summary>
///   "LUT" stands for "lookup table". (But where is this actually used...?)
/// </summary>
[BinarySchema]
[Magic("luts")]
[BasePositionScope]
public sealed partial class Luts : IBinaryConvertible {
  [WSizeOfBasePositionScope]
  private uint chunkSize_;

  [WElementCountOf(nameof(Offset))]
  [WElementCountOf(nameof(luts))]
  private uint lutSetCount_;

  [Unknown]
  public uint unk;

  [RElementCount(nameof(lutSetCount_))]
  public uint[] Offset { get; set; }

  [RElementCount(nameof(lutSetCount_))]
  public LutSet[] luts { get; set; }
}