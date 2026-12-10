using fin.schema;

using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.cmb.luts;

/// <summary>
///   "LUT" stands for "lookup table". (But where is this actually used...?)
/// </summary>
[BinarySchema]
public sealed partial class Luts : IBinaryConvertible {
  [WLengthOfSequence(nameof(Offset))]
  [WLengthOfSequence(nameof(luts))]
  private uint lutSetCount_;

  [Unknown]
  public uint unk;

  [RSequenceLength(nameof(lutSetCount_))]
  public uint[] Offset { get; set; }

  [RSequenceLength(nameof(lutSetCount_))]
  public LutSet[] luts { get; set; }
}