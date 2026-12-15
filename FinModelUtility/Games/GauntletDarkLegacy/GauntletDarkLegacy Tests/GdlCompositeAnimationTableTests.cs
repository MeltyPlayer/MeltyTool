using gdl.api;
using gdl.schema.anim;

using NUnit.Framework;

using Assert = NUnit.Framework.Assert;

namespace gdl;

public sealed class GdlCompositeAnimationTableTests {
  [Test]
  public void TestOmitsConsumedChildrenAndResolvesExplicitComposites() {
    ATreeSequence[] headers = [
        MakeHeader_("READY", 15, 30, true),
        MakeHeader_("WALK1", 12, 30, false),
        MakeHeader_("WALK2", 11, 30, false),
        MakeHeader_("ATTSLOW1", 5, 30, false),
        MakeHeader_("ATTSLOW1R", 7, 30, false),
        MakeHeader_("ATTFIREL", 10, 30, false),
        MakeHeader_("ATTFIRELR", 12, 30, false),
        MakeHeader_("ATTFIRER", 10, 30, false),
        MakeHeader_("ATTFIRERR", 12, 30, false),
        MakeHeader_("ATTACK1", 8, 30, false),
        MakeHeader_("ATTACK1R", 9, 30, false),
        MakeHeader_("MAGICS", 6, 30, false),
        MakeHeader_("MAGICR", 8, 30, false),
    ];

    var resolved = GdlCompositeAnimationTable.BuildLogicalAnimations(headers)
                                             .ToDictionary(a => a.Name);

    Assert.That(resolved["READY"].HeaderIndices, Is.EqualTo([0]));
    Assert.That(resolved["READY"].Loop, Is.True);

    Assert.That(resolved["WALK"].HeaderIndices, Is.EqualTo([1, 2]));
    Assert.That(resolved["WALK"].Loop, Is.True);

    Assert.That(resolved["ATTSLOW1"].HeaderIndices, Is.EqualTo([3, 4]));
    Assert.That(resolved["ATTSLOW1"].Loop, Is.False);

    Assert.That(resolved["ATTFIREL"].HeaderIndices, Is.EqualTo([5, 6]));
    Assert.That(resolved["ATTFIRER"].HeaderIndices, Is.EqualTo([7, 8]));

    Assert.That(resolved["ATTACK1"].HeaderIndices, Is.EqualTo([9, 10]));
    Assert.That(resolved["MAGIC"].HeaderIndices, Is.EqualTo([11, 12]));

    foreach (var omittedChild in new[] {
                 "WALK1",
                 "WALK2",
                 "ATTSLOW1R",
                 "ATTFIRELR",
                 "ATTFIRERR",
                 "ATTACK1R",
                 "MAGICS",
                 "MAGICR",
                 "RUN",
             }) {
      Assert.That(resolved.ContainsKey(omittedChild),
                  Is.False,
                  omittedChild);
    }
  }

  [Test]
  public void TestRescalesMixedFrameRatesWithLcm() {
    ATreeSequence[] headers = [
        MakeHeader_("ATTLOW1", 12, 24, false),
        MakeHeader_("ATTLOW2", 9, 24, false),
        MakeHeader_("ATTLOWR", 18, 30, false),
    ];

    var resolved = GdlCompositeAnimationTable.BuildLogicalAnimations(headers)
                                             .ToDictionary(a => a.Name);

    var attLow = resolved["ATTLOW"];
    Assert.That(attLow.TargetFrameRate, Is.EqualTo(120));
    Assert.That(attLow.PartFrameScales, Is.EqualTo([5, 5, 4]));
    Assert.That(attLow.Loop, Is.False);

    Assert.That(resolved.ContainsKey("ATTLOW1"), Is.False);
    Assert.That(resolved.ContainsKey("ATTLOW2"), Is.False);
    Assert.That(resolved.ContainsKey("ATTLOWR"), Is.False);
  }

  [Test]
  public void TestResolvesObjectAnimationPartsBySequenceIndex() {
    Assert.That(
        GdlCompositeAnimationTable.TrySplitObjectAnimationMeshName(
            "BITE6F02",
            out var prefix,
            out var lengthOfIndex,
            out var firstIndex),
        Is.True);
    Assert.That(prefix, Is.EqualTo("BITE6"));
    Assert.That(lengthOfIndex, Is.EqualTo(2));
    Assert.That(firstIndex, Is.EqualTo(2));

    var atree = new ATreeHeader {
        Name = "CHIM",
        ATreeSequences = [
            MakeHeader_("READY", 40, 30, true),
            MakeHeader_("BITE", 40, 30, false),
            MakeHeader_("DEATH", 174, 30, false),
        ],
    };
    var objAnimNode = new ANodeInfo {
        MbDesc = "OANIM",
        Type = AnimType.OBJ_ANIM,
    };
    atree.ANodeInfos = [objAnimNode];
    atree.ObjectAnimationHeader.ObjectAnimationSequencesByBone.Add(
        objAnimNode,
        new ObjectAnimation { Name = "RDY400F02", FrameCount = 40 });
    atree.ObjectAnimationHeader.ObjectAnimationSequencesByBone.Add(
        objAnimNode,
        new ObjectAnimation { Name = "BITE6F02", FrameCount = 40 });
    atree.ObjectAnimationHeader.ObjectAnimationSequencesByBone.Add(
        objAnimNode,
        new ObjectAnimation { Name = "DEATH14F002", FrameCount = 174 });

    var logicalByName =
        GdlCompositeAnimationTable.BuildLogicalAnimations(atree.ATreeSequences)
                                  .ToDictionary(a => a.Name);

    var biteParts =
        GdlCompositeAnimationTable.ResolveObjectAnimationsForLogicalAnimation(
                                      atree,
                                      logicalByName["BITE"])
                                  .ToArray();
    Assert.That(biteParts.Length, Is.EqualTo(1));
    Assert.That(biteParts[0].PartIndex, Is.EqualTo(0));
    Assert.That(biteParts[0].MeshNamePrefix, Is.EqualTo("BITE6"));

    var deathParts =
        GdlCompositeAnimationTable.ResolveObjectAnimationsForLogicalAnimation(
                                      atree,
                                      logicalByName["DEATH"])
                                  .ToArray();
    Assert.That(deathParts.Length, Is.EqualTo(1));
    Assert.That(deathParts[0].PartIndex, Is.EqualTo(0));
    Assert.That(deathParts[0].MeshNamePrefix, Is.EqualTo("DEATH14"));
  }

  private static ATreeSequence MakeHeader_(
      string name,
      ushort frameCount,
      ushort frameRate,
      bool loop) => new() {
      Name = name,
      FrameCount = frameCount,
      FrameRate = frameRate,
      Loop = loop,
  };
}

