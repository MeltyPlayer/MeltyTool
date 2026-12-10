using System.Linq;

using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.cmb.mats;

[BinarySchema]
public sealed partial class Mats : IBinaryDeserializable {
  [Ignore]
  public required Version Version { get; init; }

  [SequenceLength(SchemaIntegerType.UINT32)]
  public Material[] Materials { get; set; }

  [Ignore]
  private uint TotalCombinerCount_
    => (uint) this.Materials
                  .SelectMany(material => material.texEnvStagesIndices)
                  .Max() + 1;

  [RSequenceLength(nameof(TotalCombinerCount_))]
  public Combiner[] Combiners { get; set; }
}