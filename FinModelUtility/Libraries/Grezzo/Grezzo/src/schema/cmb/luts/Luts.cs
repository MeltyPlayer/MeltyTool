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

  /// <summary>
  ///   Reserved/unused field at luts+0x0C; always 0 across all 6,658 checked
  ///   .cmb files and skipped by OoT3D and LM3D code.bin.
  /// </summary>
  [Unknown]
  public uint unk;

  [RElementCount(nameof(lutSetCount_))]
  public uint[] Offset { get; set; }

  [RElementCount(nameof(lutSetCount_))]
  public LutSet[] luts { get; set; }
}