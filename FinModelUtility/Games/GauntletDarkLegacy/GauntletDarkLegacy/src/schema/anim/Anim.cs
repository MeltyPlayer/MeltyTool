using schema.binary;
using schema.binary.attributes;

namespace gdl.schema.anim;

/// <summary>
///   Shamelessly stolen from:
///   https://github.com/haekb/io_scene_gdl/blob/master/src/anim_model.py#L5
/// </summary>
[BinarySchema]
[Endianness(Endianness.LittleEndian)]
public sealed partial class Anim : IBinaryDeserializable {
  private ushort ATreeCount { get; set; }
  public ushort Version { get; private set; }
  public uint ATreeInfoPointer { get; set; }
  public uint EffectCount { get; set; }
  public uint EffectPointer { get; set; }

  [RIf(nameof(Version), IfCompare.NotEqual, (ushort) 0)]
  public int? PsysCount { get; set; }

  [RIf(nameof(Version), IfCompare.NotEqual, (ushort) 0)]
  public int? PsysPointer { get; set; }

  [RElementCount(nameof(ATreeCount))]
  public ATreeInfo[] Atrees { get; set; }
}