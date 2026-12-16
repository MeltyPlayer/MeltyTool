using fin.data.lazy;
using fin.io;
using fin.language.equations.fixedFunction;
using fin.model;
using fin.model.io.importers;
using fin.util.strings;

using schema.binary;

using sysdolphin.schema;
using sysdolphin.schema.animation;
using sysdolphin.schema.melee;

namespace sysdolphin.api;

public sealed class MeleeModelImporter : IModelImporter<MeleeModelImporter, MeleeModelFileBundle> {
  public IModel Import(MeleeModelFileBundle modelFileBundle) {
    var datModelFileBundle = new DatModelFileBundle {
        DatFile = modelFileBundle.PrimaryDatFile,
    };

    var fighterDatFile = modelFileBundle.FighterDatFile;
    var fighterDatSubfile = fighterDatFile?
                            .ReadNew<Dat>(Endianness.BigEndian)
                            .Subfiles
                            .Single();

    var primaryNameWithoutExtension =
        modelFileBundle.PrimaryDatFile.NameWithoutExtension.ToString();

    // Skips lower-LOD meshes and marks alternate/state-only HighPoly DObjs
    // (shells, eggs, extra shields, weapons, facial swaps) hidden by default
    // based on ftData / Kirby copy tables and main.dol 0x803c1210 defaults.
    // TODO: Support LODs instead of skipping lower-LOD DObjs.
    HashSet<byte>? excludedDObjIndices = null;
    HashSet<byte>? hiddenDObjIndices = null;
    int? headBoneIndex = null;
    MeleeFighterData? fighterData = null;
    int costumeIndex = 0;
    MeleeCostumeLookupTable? costumeVisibilityTable = null;

    var fighterKind = MeleeFighterKindExtensions.TryFromDatName(
        (fighterDatFile ?? modelFileBundle.PrimaryDatFile).NameWithoutExtension.ToString());

    var kirbyCopyDatFile = modelFileBundle.KirbyCopyDatFile ??
        TryResolveKirbyCopyDatFile_(
            modelFileBundle.PrimaryDatFile,
            primaryNameWithoutExtension);
    if (kirbyCopyDatFile != null) {
      var kirbyCopyDat = kirbyCopyDatFile.ReadNew<Dat>(Endianness.BigEndian);
      var kirbyCopyData =
          kirbyCopyDat.Subfiles
                      .SelectMany(
                          s => s.GetRootNodesOfType<MeleeKirbyCopyData>())
                      .FirstOrDefault();
      if (kirbyCopyData?.LowPoly != null) {
        excludedDObjIndices = [];
        AddLookupTableByteEntries_(kirbyCopyData.LowPoly, excludedDObjIndices);
        if (kirbyCopyData.HighPoly != null) {
          var highPolyDObjIndices = new HashSet<byte>();
          AddLookupTableByteEntries_(kirbyCopyData.HighPoly, highPolyDObjIndices);
          excludedDObjIndices.ExceptWith(highPolyDObjIndices);
        }
      }

      if (kirbyCopyData != null) {
        var copyHidden =
            MeleeModelVisibilityHelper.GetDefaultHiddenKirbyCopyDObjIndices(
                kirbyCopyData);
        if (copyHidden.Count > 0) {
          hiddenDObjIndices = copyHidden;
        }
      }
    }

    if (fighterDatSubfile != null) {
      fighterData =
          fighterDatSubfile.GetRootNodesOfType<MeleeFighterData>()
                           .Single();
      headBoneIndex = fighterData.FighterBoneIds.HeadBone;

      if (kirbyCopyDatFile == null) {
        costumeIndex =
            MeleeCostumeUtil.GetCostumeIndex(primaryNameWithoutExtension);
        costumeVisibilityTable =
            fighterData.ModelLookupTables.GetCostumeVisibilityLookupTable(
                costumeIndex);
        if (costumeVisibilityTable != null) {
          excludedDObjIndices =
              MeleeModelVisibilityHelper.GetLowPolyOnlyDObjIndices(
                  costumeVisibilityTable);
          if (fighterKind == MeleeFighterKind.GAMEWATCH &&
              fighterData.GamewatchOutlineSlots is { Count: > 0 } outlineSlots) {
            // Game & Watch's ext_attr + 0x28 table (PlGw.dat 0x7a10, main.dol
            // 0x8014a434) holds 2D silhouette outline meshes drawn with
            // specAttr[5] = 0xffffff80 in a flat 2D pass (0x80080f38).
            // TODO: Support Game & Watch 2D outline pass instead of skipping.
            excludedDObjIndices.UnionWith(
                MeleeModelVisibilityHelper.GetSlotOnlyDObjIndices(
                    outlineSlots,
                    costumeVisibilityTable.HighPolySlots));
          }
          hiddenDObjIndices =
              MeleeModelVisibilityHelper.GetDefaultHiddenHighPolyDObjIndices(
                  fighterKind,
                  costumeIndex,
                  costumeVisibilityTable);
        }
      }
    }

    // Mr. Game & Watch's MObjs are all pure white CONSTANT; team/costume
    // colors come from PlGw.dat specAttr[1..4] at runtime (0x8014a420 /
    // 0x800bfb4c), defaulted to black (costume 0: 0x000000ff).
    (string Name, IColorConstant DefaultValue)? diffuseColorRegister =
        fighterKind == MeleeFighterKind.GAMEWATCH
            ? ("teamColor", ColorConstant.ZERO)
            : null;

    var finModel = new DatModelImporter().Import(
        datModelFileBundle,
        excludedDObjIndices,
        hiddenDObjIndices,
        out var files,
        out var primaryDat,
        out var finBoneByJObj,
        out var sortedJObjsAndDObjs,
        out var finMeshByDObj,
        headBoneIndex,
        diffuseColorRegister);

    var finMeshByDObjIndex =
        sortedJObjsAndDObjs.ToDictionary(t => t.dObjIndex, t => finMeshByDObj[t.dObj]);
    var visibilityEventsByActionName =
        MeleeModelVisibilityHelper.BuildVisibilityEventsByActionName(
            fighterKind,
            fighterData);

    var animationDatFile = modelFileBundle.AnimationDatFile;
    if (animationDatFile != null) {
      files.Add(animationDatFile);
    }

    if (fighterDatFile != null) {
      files.Add(fighterDatFile);
    }

    if (kirbyCopyDatFile != null) {
      files.Add(kirbyCopyDatFile);
    }

    var plCoDatFile = modelFileBundle.PlCoDatFile;
    if (plCoDatFile == null &&
        modelFileBundle.PrimaryDatFile.AssertGetParent()
                       .TryToGetExistingFile("PlCo.dat", out var fallbackPlCo)) {
      plCoDatFile = fallbackPlCo;
    }

    if (plCoDatFile != null) {
      files.Add(plCoDatFile);
    }

    var animationDat = animationDatFile?.ReadNew<Dat>(Endianness.BigEndian);

    // Adds animations
    if (animationDat != null) {
      var lazyFinAnimations = new LazyList<IModelAnimation>(i => {
        var finAnimation = finModel.AnimationManager.AddAnimation();

        finAnimation.FrameRate = 60;
        finAnimation.UseLoopingInterpolation = false;
        finAnimation.DisableNearestRotationFix = true;

        return finAnimation;
      });

      var i = 0;

      var jObjs = primaryDat.JObjs.ToArray();
      PlCoBoneMapper? plCoBoneMapper = null;
      bool triedLoadingPlCo = false;

      foreach (var animationDatSubfile in animationDat.Subfiles) {
        foreach (var (figaTree, figaTreeName) in animationDatSubfile
                     .GetRootNodesWithNamesOfType<FigaTree>()) {
          var finAnimation = lazyFinAnimations[i++];
          finAnimation.Name = figaTreeName.SubstringAfter("Share_ACTION_")
                                          .SubstringUpTo("_figatree");
          finAnimation.FrameCount = (int) figaTree.FrameCount;

          IEnumerable<(JObj jObj, LinkedList<FigaTreeTrack> trackNode)> pairs;
          var needsPlCoMapping =
              (figaTree.TrackNodes.Count != jObjs.Length ||
               figaTreeName.StartsWith("PlyTaro_", StringComparison.Ordinal)) &&
              fighterKind != null &&
              plCoDatFile != null;
          if (needsPlCoMapping) {
            if (!triedLoadingPlCo) {
              triedLoadingPlCo = true;
              plCoBoneMapper = PlCoBoneMapper.TryFromDatFile(plCoDatFile!);
            }

            pairs = plCoBoneMapper != null
                ? plCoBoneMapper.MapTrackNodes(fighterKind, jObjs, figaTree, figaTreeName)
                : jObjs.Zip(figaTree.TrackNodes);
          } else {
            pairs = jObjs.Zip(figaTree.TrackNodes);
          }

          foreach (var (jObj, trackNode) in pairs) {
            var finBone = finBoneByJObj[jObj];
            var boneTracks = finAnimation.GetOrCreateBoneTracks(finBone);

            DatBoneTracksHelper.AddDatKeyframesToBoneTracks(trackNode,
              boneTracks);
          }

          var dynamicChains = fighterData?.DynamicBehaviors?.Chains;
          if (dynamicChains is { Count: > 0 }) {
            MeleeDynamicsRestPoseHelper.ApplyRestPoses(
                jObjs,
                finBoneByJObj,
                dynamicChains,
                finAnimation);
          }

          if (costumeVisibilityTable != null) {
            var shortActionName = finAnimation.Name;
            var subactionEvents =
                visibilityEventsByActionName.GetValueOrDefault(shortActionName);
            var hardcodedEvents =
                MeleeModelVisibilityHelper.TryGetHardcodedActionVisibilityEvents(
                    fighterKind,
                    shortActionName);
            IReadOnlyList<ModelPartVisibilityEvent>? visibilityEvents =
                (subactionEvents, hardcodedEvents) switch {
                    (null, null) => null,
                    (not null, null) => subactionEvents,
                    (null, not null) => hardcodedEvents,
                    (not null, not null) => [.. hardcodedEvents, .. subactionEvents],
                };
            if (visibilityEvents is { Count: > 0 }) {
              MeleeModelVisibilityHelper.ApplyActionVisibilityToAnimation(
                  fighterKind,
                  costumeIndex,
                  costumeVisibilityTable,
                  hiddenDObjIndices,
                  finMeshByDObjIndex,
                  visibilityEvents,
                  finAnimation);
            }
          }
        }
      }
    }

    return finModel;
  }

  private static IReadOnlyTreeFile? TryResolveKirbyCopyDatFile_(
      IReadOnlyTreeFile primaryDatFile,
      string primaryNameWithoutExtension) {
    var victimSuffix = MeleeCostumeUtil.TryGetKirbyCopyVictimSuffix(
        primaryNameWithoutExtension);
    if (victimSuffix == null) {
      return null;
    }

    return primaryDatFile.AssertGetParent()
                         .TryToGetExistingFile($"PlKbCp{victimSuffix}.dat",
                                               out var copyFile)
        ? copyFile
        : null;
  }

  private static void AddLookupTableByteEntries_(
      MeleeLookupTable lookupTable,
      HashSet<byte> indices) {
    foreach (var lookupEntry in lookupTable.LookupEntries ?? []) {
      foreach (var byteEntry in lookupEntry.ByteEntries) {
        indices.Add(byteEntry);
      }
    }
  }
}