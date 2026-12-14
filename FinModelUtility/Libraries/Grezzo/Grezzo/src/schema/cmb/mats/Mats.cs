using System.Linq;

using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.cmb.mats;

[BinarySchema]
[Magic("mats")]
[BasePositionScope]
public sealed partial class Mats : IBinaryConvertible {
  [WSizeOfBasePositionScope]
  private uint chunkSize_;

  [ElementCount<uint>]
  public Material[] Materials { get; set; }

  [Ignore]
  private uint TotalCombinerCount_
    => (uint) this.Materials
                  .SelectMany(material => material.texEnvStagesIndices)
                  .Max() + 1;

  [RElementCount(nameof(TotalCombinerCount_))]
  public Combiner[] Combiners { get; set; }
}