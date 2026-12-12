using System;
using System.Collections.Generic;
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

  [Ignore]
  public ISection[] Sections { get; set; }

  [RLogic]
  private void ReadSections_(IBinaryReader br) {
    var sections = new List<ISection>();

    while (!br.Eof) {
      var sectionType = (SectionType) br.ReadUInt32();
      switch (sectionType) {
        case 0: {
          break;
        }
        case SectionType.SECTION_1: {
          sections.Add(br.ReadNew<JointSection>());
          break;
        }
        case SectionType.ANIMATION: {
          sections.Add(br.ReadNew<AnimationSection>());
          break;
        }
        case SectionType.MESH: {
          sections.Add(br.ReadNew<MeshSection>());
          break;
        }
        case SectionType.SECTION_6: {
          sections.Add(br.ReadNew<MaterialSection>());
          break;
        }
        default: throw new ArgumentOutOfRangeException();
      }
    }

    this.Sections = sections.ToArray();
  }

  public void Write(IBinaryWriter bw) {
    bw.WriteUInt32(this.maybeSize_);
    bw.WriteUInt32(this.StartFrame);
    bw.WriteUInt32(this.EndFrame);
    bw.WriteUInt32(this.FrameRate);
    bw.WriteVector3(this.unkVec3_);

    foreach (var section in this.Sections) {
      section.Write(bw);
    }
  }
}