using sysdolphin.api;
using sysdolphin.schema;
using sysdolphin.schema.animation;
using sysdolphin.schema.melee;

using Assert = NUnit.Framework.Assert;

namespace sysdolphin;

public sealed class PlCoBoneMapperTests {
  private static MeleeFighterCommonData CreateKirbyCommonData_() {
    var commonData = new MeleeFighterCommonData();
    commonData.PartInfos[(int) MeleeFighterKind.KIRBY] = new PlCoFighterPartInfo {
        PartToJoint = new byte[59],
    };

    var entries = new List<PlCoDynamicBoneEntry>();
    // CpPr group (4 bones, JObj indices 7..10)
    entries.AddRange([
        new PlCoDynamicBoneEntry { PartIndex = 7, ParentPartIndex = 6, AttachMode = 1, CopyJObjIndex = 7 },
        new PlCoDynamicBoneEntry { PartIndex = 8, ParentPartIndex = 7, AttachMode = 0, CopyJObjIndex = 8 },
        new PlCoDynamicBoneEntry { PartIndex = 9, ParentPartIndex = 8, AttachMode = 0, CopyJObjIndex = 9 },
        new PlCoDynamicBoneEntry { PartIndex = 10, ParentPartIndex = 9, AttachMode = 0, CopyJObjIndex = 10 },
    ]);
    // CpMt group (7 bones, JObj indices 22..28)
    entries.AddRange([
        new PlCoDynamicBoneEntry { PartIndex = 28, ParentPartIndex = 12, AttachMode = 2, CopyJObjIndex = 22 },
        new PlCoDynamicBoneEntry { PartIndex = 29, ParentPartIndex = 28, AttachMode = 0, CopyJObjIndex = 23 },
        new PlCoDynamicBoneEntry { PartIndex = 30, ParentPartIndex = 29, AttachMode = 0, CopyJObjIndex = 24 },
        new PlCoDynamicBoneEntry { PartIndex = 31, ParentPartIndex = 30, AttachMode = 0, CopyJObjIndex = 25 },
        new PlCoDynamicBoneEntry { PartIndex = 32, ParentPartIndex = 31, AttachMode = 0, CopyJObjIndex = 26 },
        new PlCoDynamicBoneEntry { PartIndex = 33, ParentPartIndex = 32, AttachMode = 0, CopyJObjIndex = 27 },
        new PlCoDynamicBoneEntry { PartIndex = 34, ParentPartIndex = 33, AttachMode = 0, CopyJObjIndex = 28 },
    ]);
    // CpFc group (2 bones, JObj indices 11..12)
    entries.AddRange([
        new PlCoDynamicBoneEntry { PartIndex = 15, ParentPartIndex = 14, AttachMode = 3, CopyJObjIndex = 11 },
        new PlCoDynamicBoneEntry { PartIndex = 16, ParentPartIndex = 15, AttachMode = 3, CopyJObjIndex = 12 },
    ]);

    commonData.DynamicBoneTables[(int) MeleeFighterKind.KIRBY] =
        new PlCoDynamicBoneTable {
            Entries = entries.ToArray(),
        };
    return commonData;
  }

  private static JObj[] CreateJObjs_(int count)
    => Enumerable.Range(0, count).Select(_ => new JObj()).ToArray();

  private static FigaTree CreateFigaTree_(int trackCount) {
    var tree = new FigaTree();
    for (var i = 0; i < trackCount; ++i) {
      tree.TrackNodes.AddLast(new LinkedList<FigaTreeTrack>());
    }
    return tree;
  }

  [Test]
  [TestCase(48, new[] { 11, 12 })]
  [TestCase(50, new[] { 7, 8, 9, 10 })]
  [TestCase(53, new[] { 22, 23, 24, 25, 26, 27, 28 })]
  public void TestMapsBaseTracksOntoKirbyCopyModels(
      int modelJObjCount,
      int[] expectedSkippedIndices) {
    var mapper = new PlCoBoneMapper(CreateKirbyCommonData_());
    var jObjs = CreateJObjs_(modelJObjCount);
    var figaTree = CreateFigaTree_(46);
    var tracks = figaTree.TrackNodes.ToArray();

    var mapped = mapper.MapTrackNodes(MeleeFighterKind.KIRBY, jObjs, figaTree)
                       .ToArray();

    Assert.That(mapped.Length, Is.EqualTo(46));

    var mappedJObjIndices = mapped.Select(p => Array.IndexOf(jObjs, p.jObj))
                                  .ToArray();
    var expectedJObjIndices = Enumerable.Range(0, modelJObjCount)
                                        .Where(i => !expectedSkippedIndices.Contains(i))
                                        .ToArray();
    Assert.That(mappedJObjIndices, Is.EqualTo(expectedJObjIndices));

    for (var i = 0; i < 46; ++i) {
      Assert.That(mapped[i].trackNode, Is.SameAs(tracks[i]));
    }
  }

  [Test]
  public void TestMapsCopyTracksOntoBaseKirbyModel() {
    var mapper = new PlCoBoneMapper(CreateKirbyCommonData_());
    var jObjs = CreateJObjs_(46);
    var figaTree = CreateFigaTree_(50);
    var tracks = figaTree.TrackNodes.ToArray();

    var mapped = mapper.MapTrackNodes(MeleeFighterKind.KIRBY, jObjs, figaTree)
                       .ToArray();

    Assert.That(mapped.Length, Is.EqualTo(46));
    var expectedTrackIndices = Enumerable.Range(0, 50)
                                         .Where(i => i is < 7 or > 10)
                                         .ToArray();
    for (var i = 0; i < 46; ++i) {
      Assert.That(mapped[i].jObj, Is.SameAs(jObjs[i]));
      Assert.That(mapped[i].trackNode, Is.SameAs(tracks[expectedTrackIndices[i]]));
    }
  }
}
