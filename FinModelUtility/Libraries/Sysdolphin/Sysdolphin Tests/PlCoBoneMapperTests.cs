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

  [Test]
  public void TestMapsPlyTaroCommonPartTracksOntoKoopa() {
    var commonPartToPart = Enumerable.Repeat((byte) 0xFF,
                                             PlCoFighterPartInfo.COMMON_PART_COUNT)
                                     .ToArray();
    commonPartToPart[1] = 1;
    commonPartToPart[16] = 29;
    commonPartToPart[23] = 36;
    commonPartToPart[41] = 63;
    commonPartToPart[49] = 69;

    var commonData = new MeleeFighterCommonData();
    commonData.PartInfos[(int) MeleeFighterKind.KOOPA] = new PlCoFighterPartInfo {
        PartToJoint = new byte[76],
        CommonPartToPart = commonPartToPart,
    };

    var mapper = new PlCoBoneMapper(commonData);
    var jObjs = CreateJObjs_(76);
    var figaTree = CreateFigaTree_(52);
    var tracks = figaTree.TrackNodes.ToArray();

    var mapped = mapper.MapTrackNodes(
                           MeleeFighterKind.KOOPA,
                           jObjs,
                           figaTree,
                           "PlyTaro_Share_ACTION_TKoopaThrowLw_figatree")
                       .ToArray();

    Assert.That(mapped.Length, Is.EqualTo(5));
    Assert.That(mapped[0], Is.EqualTo((jObjs[1], tracks[1])));
    Assert.That(mapped[1], Is.EqualTo((jObjs[29], tracks[16])));
    Assert.That(mapped[2], Is.EqualTo((jObjs[36], tracks[23])));
    Assert.That(mapped[3], Is.EqualTo((jObjs[63], tracks[41])));
    Assert.That(mapped[4], Is.EqualTo((jObjs[69], tracks[49])));
  }

  [Test]
  [TestCase(46, 32)]
  [TestCase(50, 36)]
  public void TestMapsPlyTaroCommonPartTracksOntoKirbyWithDynamicBones(
      int modelJObjCount,
      int expectedLeftHipJObjIndex) {
    var commonData = CreateKirbyCommonData_();
    var commonPartToPart = Enumerable.Repeat((byte) 0xFF,
                                             PlCoFighterPartInfo.COMMON_PART_COUNT)
                                     .ToArray();
    commonPartToPart[1] = 1;
    commonPartToPart[6] = 45;
    commonPartToPart[53] = 58;
    commonData.PartInfos[(int) MeleeFighterKind.KIRBY]!.CommonPartToPart =
        commonPartToPart;

    var mapper = new PlCoBoneMapper(commonData);
    var jObjs = CreateJObjs_(modelJObjCount);
    var figaTree = CreateFigaTree_(54);
    var tracks = figaTree.TrackNodes.ToArray();

    var mapped = mapper.MapTrackNodes(
                           MeleeFighterKind.KIRBY,
                           jObjs,
                           figaTree,
                           "PlyTaro_Share_ACTION_TKirbyThrowF_figatree")
                       .ToArray();

    Assert.That(mapped.Length, Is.EqualTo(3));
    Assert.That(mapped[0], Is.EqualTo((jObjs[1], tracks[1])));
    Assert.That(mapped[1], Is.EqualTo((jObjs[expectedLeftHipJObjIndex], tracks[6])));
    Assert.That(mapped[2], Is.EqualTo((jObjs[modelJObjCount - 1], tracks[53])));
  }

  [Test]
  public void TestReadsRealPlCoCommonPartToPartTable() {
    var plCoFile = new fin.io.FinFile(
        Path.Combine(
            fin.testing.GoldenAssert
               .GetRootGoldensDirectory(
                   System.Reflection.Assembly.GetExecutingAssembly())
               .AssertGetExistingSubdir("super_smash_bros_melee/PlKbYeCpMt/input")
               .FullPath,
            "PlCo.dat"));
    var mapper = PlCoBoneMapper.TryFromDatFile(plCoFile);
    Assert.That(mapper, Is.Not.Null);

    var jObjs = CreateJObjs_(76);
    var figaTree = CreateFigaTree_(52);
    var mapped = mapper!.MapTrackNodes(
                            MeleeFighterKind.KOOPA,
                            jObjs,
                            figaTree,
                            "PlyTaro_Share_ACTION_TKoopaThrowLw_figatree")
                        .ToDictionary(p => Array.IndexOf(jObjs, p.jObj),
                                      p => p.trackNode);
    var tracks = figaTree.TrackNodes.ToArray();

    // CommonPart 16->JObj 29, 23->JObj 36 (left fingers), 41->JObj 63 (right fingers), 49->JObj 69.
    Assert.That(mapped[29], Is.SameAs(tracks[16]));
    Assert.That(mapped[36], Is.SameAs(tracks[23]));
    Assert.That(mapped[63], Is.SameAs(tracks[41]));
    Assert.That(mapped[69], Is.SameAs(tracks[49]));
    // Hair dynamics chain (JObj 49..50) is never driven by CommonPart tracks.
    Assert.That(mapped.ContainsKey(49), Is.False);
    Assert.That(mapped.ContainsKey(50), Is.False);
  }
}
