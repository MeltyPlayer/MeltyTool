using System.Numerics;

using fin.schema;

using schema.binary;
using schema.binary.attributes;

namespace tlpe.scb;

[BinarySchema]
[Endianness(Endianness.LittleEndian)]
public sealed partial class Scb : IBinaryConvertible {
  [Unknown]
  private uint maybeSize_;

  public uint StartFrame { get; set; }

  public uint EndFrame { get; set; }

  public uint FrameRate { get; set; }

  [Unknown]
  private Vector3 unkVec3_;

  [RUntilEof]
  [SwitchOnElements(typeof(SectionType))]
  [SwitchCase((SectionType) 0, null)]
  [SwitchCase(SectionType.SECTION_1, typeof(JointSection))]
  [SwitchCase(SectionType.ANIMATION, typeof(AnimationSection))]
  [SwitchCase(SectionType.MESH, typeof(MeshSection))]
  [SwitchCase(SectionType.SECTION_6, typeof(MaterialSection))]
  public ISection?[] Sections { get; set; } = [];
}