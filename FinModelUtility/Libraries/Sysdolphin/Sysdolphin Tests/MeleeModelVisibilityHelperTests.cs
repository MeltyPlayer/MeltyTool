using System.Reflection;

using fin.io;
using fin.model;
using fin.testing;

using schema.binary;

using sysdolphin.api;
using sysdolphin.schema.melee;

using Assert = NUnit.Framework.Assert;

namespace sysdolphin;

public sealed class MeleeModelVisibilityHelperTests {
  [Test]
  public void TestRetainsJObjSubmeshHierarchyAndDefaultVisibilityInModels() {
    var rootGoldensDir =
        GoldenAssert.GetRootGoldensDirectory(Assembly.GetExecutingAssembly());
    var meleeGoldens = GoldenAssert.GetGoldenDirectories(rootGoldensDir)
                                   .Single(d => d.Name is "super_smash_bros_melee");

    // TyBField: JObj 0 -> JObj 1..5 -> DObjs as submeshes.
    var tyBFieldInput =
        meleeGoldens.AssertGetExistingSubdir("TyBField")
                    .AssertGetExistingSubdir("input");
    var tyBFieldModel = new DatModelImporter().Import(new DatModelFileBundle {
        DatFile = tyBFieldInput.AssertGetExistingFile("TyBField.dat"),
    });
    Assert.That(tyBFieldModel.Skin.RootMeshes.Count, Is.EqualTo(1));
    var tyRoot = tyBFieldModel.Skin.RootMeshes[0];
    Assert.That(tyRoot.SubMeshes.Count, Is.EqualTo(5));
    Assert.That(tyRoot.SubMeshes.All(sm => sm.SubMeshes.Count > 0), Is.True);

    // PlPeYe: weapons in slot 3 and alt hands in slot 4[1] hidden by default.
    var plPeYeInput = meleeGoldens.AssertGetExistingSubdir("PlPeYe")
                                  .AssertGetExistingSubdir("input");
    var plPeYeModel = new MeleeModelImporter().Import(
        new MeleeModelGoldenTests().GetFileBundleFromDirectory(plPeYeInput));
    Assert.That(plPeYeModel.Skin.RootMeshes.Count, Is.EqualTo(1));
    Assert.That(
        plPeYeModel.Skin.Meshes.Any(m => m.SubMeshes.Count > 0),
        Is.True);
    Assert.That(
        plPeYeModel.Skin.Meshes.Count(
            m => m.Primitives.Count > 0 &&
                 m.DefaultDisplayState == MeshDisplayState.HIDDEN),
        Is.EqualTo(14));

    // PlGwNr: 39 2D-outline DObjs and 38 LowPoly DObjs are excluded, leaving
    // only the 39 HighPoly meshes with a black "teamColor" register, while
    // animations with SetModelPart (Wait2) and C callbacks (SpecialLw) drive
    // MeshTracks.
    var plGwNrInput = meleeGoldens.AssertGetExistingSubdir("PlGwNr")
                                  .AssertGetExistingSubdir("input");
    var plGwNrModel = new MeleeModelImporter().Import(
        new MeleeModelGoldenTests().GetFileBundleFromDirectory(plGwNrInput));
    Assert.That(plGwNrModel.Skin.RootMeshes.Count, Is.EqualTo(1));
    Assert.That(
        plGwNrModel.Skin.Meshes.Count(m => m.Primitives.Count > 0),
        Is.EqualTo(39));
    Assert.That(
        plGwNrModel.Skin.Meshes.Count(
            m => m.Primitives.Count > 0 &&
                 m.DefaultDisplayState == MeshDisplayState.HIDDEN),
        Is.EqualTo(26));
    var teamColorRegister =
        plGwNrModel.MaterialManager.Registers?.ColorRegisters.SingleOrDefault(
            r => r.Name == "teamColor");
    Assert.That(teamColorRegister, Is.Not.Null);
    Assert.That(teamColorRegister!.Value, Is.EqualTo(System.Numerics.Vector3.Zero));

    var wait2Anim =
        plGwNrModel.AnimationManager.Animations.Single(a => a.Name == "Wait2");
    Assert.That(wait2Anim.HasAnyMeshTracks, Is.True);

    var specialLwAnim =
        plGwNrModel.AnimationManager.Animations.Single(
            a => a.Name == "SpecialLw");
    var bucketMesh = plGwNrModel.Skin.Meshes.Single(m => m.Name == "DObj 86");
    Assert.That(
        specialLwAnim.MeshTracks[bucketMesh]
                     .DisplayStates.TryGetAtFrameWithBinarySearch(0, out var bucketF0),
        Is.True);
    Assert.That(bucketF0, Is.EqualTo(MeshDisplayState.VISIBLE));
    Assert.That(
        specialLwAnim.MeshTracks[bucketMesh]
                     .DisplayStates.TryGetAtFrameWithBinarySearch(38, out var bucketF38),
        Is.True);
    Assert.That(bucketF38, Is.EqualTo(MeshDisplayState.HIDDEN));

    var specialLwShootAnim =
        plGwNrModel.AnimationManager.Animations.Single(
            a => a.Name == "SpecialLwShoot");
    var oilMesh = plGwNrModel.Skin.Meshes.Single(m => m.Name == "DObj 103");
    Assert.That(
        specialLwShootAnim.MeshTracks[bucketMesh]
                          .DisplayStates.TryGetAtFrameWithBinarySearch(0, out var shootBucketF0),
        Is.True);
    Assert.That(shootBucketF0, Is.EqualTo(MeshDisplayState.VISIBLE));
    Assert.That(
        specialLwShootAnim.MeshTracks[oilMesh]
                          .DisplayStates.TryGetAtFrameWithBinarySearch(0, out var shootOilF0),
        Is.True);
    Assert.That(shootOilF0, Is.EqualTo(MeshDisplayState.VISIBLE));

    var attackAirFAnim =
        plPeYeModel.AnimationManager.Animations.Single(
            a => a.Name == "AttackAirF");
    Assert.That(attackAirFAnim.HasAnyMeshTracks, Is.True);
    var attackS4Anim =
        plPeYeModel.AnimationManager.Animations.Single(
            a => a.Name == "AttackS4");
    Assert.That(attackS4Anim.HasAnyMeshTracks, Is.True);

    // Peach AttackS4 merges all 3 Smash variants (golf club 55..58,
    // frying pan 74..76, tennis racket 77..80) so all 11 weapon DObjs become
    // visible simultaneously at frame 0 and hide together at frame 40.
    Assert.That(attackS4Anim.MeshTracks.Count, Is.EqualTo(11));
    foreach (var meshTrack in attackS4Anim.MeshTracks) {
      Assert.That(
          meshTrack.DisplayStates.TryGetAtFrameWithBinarySearch(0, out var vis0),
          Is.True);
      Assert.That(vis0, Is.EqualTo(MeshDisplayState.VISIBLE));
      Assert.That(
          meshTrack.DisplayStates.TryGetAtFrameWithBinarySearch(40, out var vis40),
          Is.True);
      Assert.That(vis40, Is.EqualTo(MeshDisplayState.HIDDEN));
    }
  }

  [Test]
  public void TestKirbyStoneVisibilityEnablesAllStoneFormsSimultaneously() {
    var table = ReadCostumeLookupTable_(
        [
            [[3, 4, 5], [0, 1, 2], [20, 21, 22], [25, 26], [23, 24], [27, 28, 29], [30]],
            [[6, 7, 18, 19]],
        ],
        [[], []]);

    var model = fin.model.impl.ModelImpl.CreateForViewer();
    var rootMesh = model.Skin.AddMesh();
    byte[] allDObjIndices = [0, 1, 2, 3, 4, 5, 6, 7, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30];
    var meshByDObj = allDObjIndices.ToDictionary(
        b => b,
        b => {
          var subMesh = rootMesh.AddSubMesh();
          subMesh.Name = $"DObj {b}";
          return subMesh;
        });
    var hidden = MeleeModelVisibilityHelper.GetDefaultHiddenHighPolyDObjIndices(
        MeleeFighterKind.KIRBY, 0, table);

    // SpecialLw2: all 5 stone forms active at frame 0; Kirby body/eyes hidden.
    var lw2Anim = model.AnimationManager.AddAnimation();
    lw2Anim.Name = "SpecialLw2";
    lw2Anim.FrameCount = 31;

    var lw2Events = MeleeModelVisibilityHelper.TryGetHardcodedActionVisibilityEvents(
        MeleeFighterKind.KIRBY, "SpecialLw2");
    Assert.That(lw2Events, Is.Not.Null);

    MeleeModelVisibilityHelper.ApplyActionVisibilityToAnimation(
        MeleeFighterKind.KIRBY, 0, table, hidden, meshByDObj, lw2Events!, lw2Anim);

    foreach (byte bodyIdx in new byte[] { 3, 4, 5, 6, 7, 18, 19 }) {
      Assert.That(
          lw2Anim.MeshTracks[meshByDObj[bodyIdx]]
                 .DisplayStates.TryGetAtFrameWithBinarySearch(0, out var vis),
          Is.True);
      Assert.That(vis, Is.EqualTo(MeshDisplayState.HIDDEN));
    }

    foreach (byte stoneIdx in new byte[] { 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30 }) {
      Assert.That(
          lw2Anim.MeshTracks[meshByDObj[stoneIdx]]
                 .DisplayStates.TryGetAtFrameWithBinarySearch(0, out var vis),
          Is.True);
      Assert.That(vis, Is.EqualTo(MeshDisplayState.VISIBLE));
    }

    // SpecialLw1: starts as normal Kirby on frames 0..1, begins stone flicker on frame 2.
    var lw1Anim = model.AnimationManager.AddAnimation();
    lw1Anim.Name = "SpecialLw1";
    lw1Anim.FrameCount = 29;
    var lw1Events = MeleeModelVisibilityHelper.TryGetHardcodedActionVisibilityEvents(
        MeleeFighterKind.KIRBY, "SpecialLw1");
    Assert.That(lw1Events, Is.Not.Null);

    MeleeModelVisibilityHelper.ApplyActionVisibilityToAnimation(
        MeleeFighterKind.KIRBY, 0, table, hidden, meshByDObj, lw1Events!, lw1Anim);

    Assert.That(
        lw1Anim.MeshTracks[meshByDObj[20]]
               .DisplayStates.TryGetAtFrameWithBinarySearch(0, out var lw1F0),
        Is.True);
    Assert.That(lw1F0, Is.EqualTo(MeshDisplayState.HIDDEN));
    Assert.That(
        lw1Anim.MeshTracks[meshByDObj[20]]
               .DisplayStates.TryGetAtFrameWithBinarySearch(2, out var lw1F2),
        Is.True);
    Assert.That(lw1F2, Is.EqualTo(MeshDisplayState.VISIBLE));
    Assert.That(
        lw1Anim.MeshTracks[meshByDObj[6]]
               .DisplayStates.TryGetAtFrameWithBinarySearch(2, out var bodyF2),
        Is.True);
    Assert.That(bodyF2, Is.EqualTo(MeshDisplayState.HIDDEN));
  }

  [Test]
  public void TestParseSubactionVisibilityEvents() {
    using var ms = new MemoryStream();
    using var bw = new BinaryWriter(ms);
    void WriteU32(uint v) {
      bw.Write((byte) (v >> 24));
      bw.Write((byte) (v >> 16));
      bw.Write((byte) (v >> 8));
      bw.Write((byte) v);
    }

    // Main script at offset 0:
    //   AsyncTimer 4       -> 0x08000004
    //   Subroutine(0x28)   -> 0x14000000, 0x00000028
    //   SyncTimer 10       -> 0x0400000A (frame -> 14)
    //   SetModelPart(3,-1) -> (31<<26) | (3<<19) | 0x7FFFF = 0x7C1FFFFF
    //   ResetAllModelParts -> 0x80000000
    //   ClearAllModelParts -> 0x84000000
    //   Goto(0x34)         -> 0x1C000000, 0x00000034
    WriteU32(0x08000004);
    WriteU32(0x14000000);
    WriteU32(0x00000028);
    WriteU32(0x0400000A);
    WriteU32(0x7C1FFFFF);
    WriteU32(0x80000000);
    WriteU32(0x84000000);
    WriteU32(0x1C000000);
    WriteU32(0x00000034);
    WriteU32(0x00000000); // offset 0x24 unused after Goto

    // Subroutine at offset 0x28:
    //   SetModelPart(4, 1) -> 0x7C200001
    //   Return             -> 0x18000000
    WriteU32(0x7C200001);
    WriteU32(0x18000000);
    WriteU32(0x00000000); // offset 0x30

    // Goto target at offset 0x34:
    //   AsyncTimer 39      -> 0x08000027
    //   SetModelPart(4, 0) -> 0x7C200000
    //   End                -> 0x00000000
    WriteU32(0x08000027);
    WriteU32(0x7C200000);
    WriteU32(0x00000000);

    ms.Position = 0;
    using var br = new SchemaBinaryReader(ms, Endianness.BigEndian);
    var events =
        MeleeFighterActionTableReader.ParseSubactionVisibilityEvents(br, 0);
    Assert.That(events,
                Is.EqualTo(new ModelPartVisibilityEvent[] {
                    new(4, ModelPartEventType.SET, 4, 1),
                    new(14, ModelPartEventType.SET, 3, -1),
                    new(14, ModelPartEventType.RESET_ALL, 0, 0),
                    new(14, ModelPartEventType.CLEAR_ALL, 0, 0),
                    new(39, ModelPartEventType.SET, 4, 0),
                }));
  }

  [Test]
  public void TestDefaultSlotEntriesMatchMainDolRules() {
    // Bowser / Yoshi / Young Link: all slots default to entry 0.
    Assert.That(
        MeleeModelVisibilityHelper.GetDefaultSlotEntry(
            MeleeFighterKind.KOOPA, 0, 0),
        Is.EqualTo(0));
    Assert.That(
        MeleeModelVisibilityHelper.GetDefaultSlotEntry(
            MeleeFighterKind.YOSHI, 0, 0),
        Is.EqualTo(0));
    Assert.That(
        MeleeModelVisibilityHelper.GetDefaultSlotEntry(
            MeleeFighterKind.CLINK, 0, 2),
        Is.EqualTo(0));

    // Sheik (slot 1), Ganondorf (slot 1), Roy (slot 2) hide extra slots.
    Assert.That(
        MeleeModelVisibilityHelper.GetDefaultSlotEntry(
            MeleeFighterKind.SEAK, 0, 1),
        Is.EqualTo(-1));
    Assert.That(
        MeleeModelVisibilityHelper.GetDefaultSlotEntry(
            MeleeFighterKind.GANON, 0, 1),
        Is.EqualTo(-1));
    Assert.That(
        MeleeModelVisibilityHelper.GetDefaultSlotEntry(
            MeleeFighterKind.EMBLEM, 0, 2),
        Is.EqualTo(-1));
    Assert.That(
        MeleeModelVisibilityHelper.GetDefaultSlotEntry(
            MeleeFighterKind.EMBLEM, 0, 1),
        Is.EqualTo(0));

    // Peach: slot 3 always hidden; costume 1 (Daisy) flips slots 1/6 vs 5.
    Assert.That(
        MeleeModelVisibilityHelper.GetDefaultSlotEntry(
            MeleeFighterKind.PEACH, 0, 3),
        Is.EqualTo(-1));
    Assert.That(
        MeleeModelVisibilityHelper.GetDefaultSlotEntry(
            MeleeFighterKind.PEACH, 0, 1),
        Is.EqualTo(0));
    Assert.That(
        MeleeModelVisibilityHelper.GetDefaultSlotEntry(
            MeleeFighterKind.PEACH, 0, 5),
        Is.EqualTo(-1));
    Assert.That(
        MeleeModelVisibilityHelper.GetDefaultSlotEntry(
            MeleeFighterKind.PEACH, 1, 1),
        Is.EqualTo(-1));
    Assert.That(
        MeleeModelVisibilityHelper.GetDefaultSlotEntry(
            MeleeFighterKind.PEACH, 1, 5),
        Is.EqualTo(0));
    Assert.That(
        MeleeModelVisibilityHelper.GetDefaultSlotEntry(
            MeleeFighterKind.PEACH, 1, 6),
        Is.EqualTo(-1));

    // Pichu: costume N enables slot N among slots 1..3.
    Assert.That(
        MeleeModelVisibilityHelper.GetDefaultSlotEntry(
            MeleeFighterKind.PICHU, 0, 1),
        Is.EqualTo(-1));
    Assert.That(
        MeleeModelVisibilityHelper.GetDefaultSlotEntry(
            MeleeFighterKind.PICHU, 1, 1),
        Is.EqualTo(0));
    Assert.That(
        MeleeModelVisibilityHelper.GetDefaultSlotEntry(
            MeleeFighterKind.PICHU, 1, 2),
        Is.EqualTo(-1));
    Assert.That(
        MeleeModelVisibilityHelper.GetDefaultSlotEntry(
            MeleeFighterKind.PICHU, 3, 3),
        Is.EqualTo(0));

    // Game & Watch: only slots 0, 2, 3 enabled by default.
    Assert.That(
        MeleeModelVisibilityHelper.GetDefaultSlotEntry(
            MeleeFighterKind.GAMEWATCH, 0, 0),
        Is.EqualTo(0));
    Assert.That(
        MeleeModelVisibilityHelper.GetDefaultSlotEntry(
            MeleeFighterKind.GAMEWATCH, 0, 1),
        Is.EqualTo(-1));
    Assert.That(
        MeleeModelVisibilityHelper.GetDefaultSlotEntry(
            MeleeFighterKind.GAMEWATCH, 0, 3),
        Is.EqualTo(0));
    Assert.That(
        MeleeModelVisibilityHelper.GetDefaultSlotEntry(
            MeleeFighterKind.GAMEWATCH, 0, 5),
        Is.EqualTo(-1));
  }

  [Test]
  public void TestHiddenHighPolyAndLowPolyOnlyDObjIndices() {
    var table = ReadCostumeLookupTable_(
        [
            [[0, 1, 2], [78, 79]], // slot 0: default entry 0 visible, entry 1 hidden
            [[57], [80]],          // slot 1: hidden for Ganon (-1), entry 0 visible for Clink
        ],
        [
            [[29, 30]],            // LP-only
            [[1]],                 // Shared with HP (like Wireframe) -> must NOT be excluded
        ]);

    var clinkHidden =
        MeleeModelVisibilityHelper.GetDefaultHiddenHighPolyDObjIndices(
            MeleeFighterKind.CLINK,
            0,
            table);
    Assert.That(clinkHidden, Is.EquivalentTo(new byte[] { 78, 79, 80 }));

    var ganonHidden =
        MeleeModelVisibilityHelper.GetDefaultHiddenHighPolyDObjIndices(
            MeleeFighterKind.GANON,
            0,
            table);
    Assert.That(ganonHidden, Is.EquivalentTo(new byte[] { 57, 78, 79, 80 }));

    var lowPolyOnly =
        MeleeModelVisibilityHelper.GetLowPolyOnlyDObjIndices(table);
    Assert.That(lowPolyOnly, Is.EquivalentTo(new byte[] { 29, 30 }));
  }

  private static MeleeCostumeLookupTable ReadCostumeLookupTable_(
      byte[][][] hpSlots,
      byte[][][] lpSlots) {
    using var ms = new MemoryStream();
    using var bw = new BinaryWriter(ms);

    void WriteU32(uint v) {
      bw.Write((byte) (v >> 24));
      bw.Write((byte) (v >> 16));
      bw.Write((byte) (v >> 8));
      bw.Write((byte) v);
    }

    uint Pad4() {
      while ((ms.Position & 3) != 0) {
        bw.Write((byte) 0);
      }
      return (uint) ms.Position;
    }

    uint WriteSlotArray(byte[][][] slots) {
      var entryArrayOffsets = new uint[slots.Length];
      for (var s = 0; s < slots.Length; s++) {
        var entries = slots[s];
        var byteOffsets = new uint[entries.Length];
        for (var e = 0; e < entries.Length; e++) {
          byteOffsets[e] = Pad4();
          bw.Write(entries[e]);
        }

        entryArrayOffsets[s] = Pad4();
        for (var e = 0; e < entries.Length; e++) {
          WriteU32((uint) entries[e].Length);
          WriteU32(byteOffsets[e]);
        }
      }

      var tableOffset = Pad4();
      for (var s = 0; s < slots.Length; s++) {
        WriteU32((uint) slots[s].Length);
        WriteU32(entryArrayOffsets[s]);
      }
      return tableOffset;
    }

    // Reserve 36-byte MeleeModelLookupTables + 16-byte costume entry header.
    bw.Write(new byte[36 + 16]);
    var hpOffset = WriteSlotArray(hpSlots);
    var lpOffset = WriteSlotArray(lpSlots);

    ms.Position = 0;
    WriteU32((uint) hpSlots.Length); // VisibilityLookupLength
    WriteU32(36);                    // CostumeVisibilityLookupTableOffset
    WriteU32(0);                     // MaterialLookupLength
    WriteU32(0);                     // CostumeMaterialLookupTableOffset
    ms.Position = 36;
    WriteU32(hpOffset);
    WriteU32(lpOffset);
    WriteU32(0);
    WriteU32(0);

    ms.Position = 0;
    using var br = new SchemaBinaryReader(ms, Endianness.BigEndian);
    return br.ReadNew<MeleeModelLookupTables>().GetCostumeVisibilityLookupTable(0)!;
  }
}
