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

    // PlGwNr: hidden slots stay hidden while body + visible items stay visible,
    // and animations with SetModelPart (e.g. Wait2) populate MeshTracks.
    var plGwNrInput = meleeGoldens.AssertGetExistingSubdir("PlGwNr")
                                  .AssertGetExistingSubdir("input");
    var plGwNrModel = new MeleeModelImporter().Import(
        new MeleeModelGoldenTests().GetFileBundleFromDirectory(plGwNrInput));
    Assert.That(plGwNrModel.Skin.RootMeshes.Count, Is.EqualTo(1));
    Assert.That(
        plGwNrModel.Skin.Meshes.Count(
            m => m.Primitives.Count > 0 &&
                 m.DefaultDisplayState == MeshDisplayState.HIDDEN),
        Is.EqualTo(26));
    var wait2Anim =
        plGwNrModel.AnimationManager.Animations.Single(a => a.Name == "Wait2");
    Assert.That(wait2Anim.HasAnyMeshTracks, Is.True);

    var attackAirFAnim =
        plPeYeModel.AnimationManager.Animations.Single(
            a => a.Name == "AttackAirF");
    Assert.That(attackAirFAnim.HasAnyMeshTracks, Is.True);
    var attackS4Anim =
        plPeYeModel.AnimationManager.Animations.Single(
            a => a.Name == "AttackS4");
    Assert.That(attackS4Anim.HasAnyMeshTracks, Is.True);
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
