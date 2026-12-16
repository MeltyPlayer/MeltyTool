using fin.data.lazy;
using fin.io;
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

    // Skips lower-LOD meshes based on data from fighter / Kirby copy files.
    // TODO: Support LODs instead of skipping lower-LOD DObjs.
    HashSet<byte>? lowPolyDObjIndices = null;
    int? headBoneIndex = null;
    MeleeFighterData? fighterData = null;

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
        lowPolyDObjIndices = [];
        AddLookupTableByteEntries_(kirbyCopyData.LowPoly, lowPolyDObjIndices);
      }
    }

    if (fighterDatSubfile != null) {
      fighterData =
          fighterDatSubfile.GetRootNodesOfType<MeleeFighterData>()
                           .Single();
      headBoneIndex = fighterData.FighterBoneIds.HeadBone;

      if (lowPolyDObjIndices == null) {
        var costumeIndex =
            MeleeCostumeUtil.GetCostumeIndex(primaryNameWithoutExtension);
        var costumeVisibilityTable =
            fighterData.ModelLookupTables.GetCostumeVisibilityLookupTable(
                costumeIndex);
        var lowPolySlots = costumeVisibilityTable?.LowPolySlots;
        if (lowPolySlots != null) {
          lowPolyDObjIndices = [];
          foreach (var slot in lowPolySlots) {
            AddLookupTableByteEntries_(slot, lowPolyDObjIndices);
          }
        }
      }
    }

    var finModel = new DatModelImporter().Import(
        datModelFileBundle,
        lowPolyDObjIndices,
        out var files,
        out var primaryDat,
        out var finBoneByJObj,
        out _,
        out _,
        headBoneIndex);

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
      var fighterKind = MeleeFighterKindExtensions.TryFromDatName(
          (fighterDatFile ?? modelFileBundle.PrimaryDatFile).NameWithoutExtension.ToString());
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
          if (figaTree.TrackNodes.Count != jObjs.Length &&
              fighterKind != null &&
              plCoDatFile != null) {
            if (!triedLoadingPlCo) {
              triedLoadingPlCo = true;
              plCoBoneMapper = PlCoBoneMapper.TryFromDatFile(plCoDatFile);
            }

            pairs = plCoBoneMapper != null
                ? plCoBoneMapper.MapTrackNodes(fighterKind, jObjs, figaTree)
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