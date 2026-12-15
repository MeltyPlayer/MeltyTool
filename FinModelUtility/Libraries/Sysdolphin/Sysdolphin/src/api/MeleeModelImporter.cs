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

    // Skips lower-LOD meshes based on data from fighter file.
    // TODO: Support LODs instead of skipping lower-LOD DObjs.
    HashSet<byte>? lowPolyDObjIndices = null;
    int? headBoneIndex = null;
    if (fighterDatSubfile != null) {
      var fighterData =
          fighterDatSubfile.GetRootNodesOfType<MeleeFighterData>()
                           .Single();
      headBoneIndex = fighterData.FighterBoneIds.HeadBone;

      var lowPoly = fighterData.ModelLookupTables
                               .CostumeVisibilityLookupTable
                               ?.LowPoly;
      if (lowPoly != null) {
        lowPolyDObjIndices = [];
        foreach (var lookupEntry in lowPoly.LookupEntries ?? []) {
          foreach (var byteEntry in lookupEntry.ByteEntries) {
            lowPolyDObjIndices.Add(byteEntry);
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
        }
      }
    }

    return finModel;
  }
}