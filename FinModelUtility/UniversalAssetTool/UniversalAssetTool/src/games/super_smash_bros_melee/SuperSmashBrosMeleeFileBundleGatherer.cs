using sysdolphin.api;
using sysdolphin.schema.melee;

using fin.io;
using fin.io.bundles;
using fin.util.progress;

using ssm.api;

namespace uni.games.super_smash_bros_melee;

// https://wiki.dolphin-emu.org/index.php?title=GALE01
[GameIDs("GALE01", "GALJ01", "GALP01")]
public sealed class SuperSmashBrosMeleeFileBundleGatherer
    : BGameCubeFileBundleGatherer {
  private const string STAGE_PREFIX = "Gr";
  private const string TROPHY_PREFIX = "Ty";

  private const string CHARACTER_PREFIX = "Pl";
  private const string ANIMATION_SUFFIX = "AJ";

  public override string Name => "super_smash_bros_melee";
  public override string Title => "Super Smash Bros. Melee";

  protected override void GatherFileBundlesFromHierarchy(
      IFileBundleOrganizer organizer,
      IMutablePercentageProgress mutablePercentageProgress,
      IFileHierarchy fileHierarchy) {
    var stageFiles = new LinkedList<IFileHierarchyFile>();
    var trophyFiles = new LinkedList<IFileHierarchyFile>();
    var plFilesByNameWithoutExtension =
        new Dictionary<string, IFileHierarchyFile>();

    foreach (var ssmFile in
             fileHierarchy.Root.FilesWithExtensionRecursive(".ssm")) {
      organizer.Add(new SsmAudioFileBundle {
         SsmFile = ssmFile,
      });
    }

    foreach (var datFile in fileHierarchy.Root.FilesWithExtension(".dat")) {
      var datNameWithoutExtension = datFile.NameWithoutExtension;

      if (datNameWithoutExtension.StartsWith(STAGE_PREFIX)) {
        stageFiles.AddLast(datFile);
        continue;
      }

      if (datNameWithoutExtension.StartsWith(TROPHY_PREFIX)) {
        trophyFiles.AddLast(datFile);
        continue;
      }

      if (datNameWithoutExtension.StartsWith(CHARACTER_PREFIX)) {
        plFilesByNameWithoutExtension.Add(datNameWithoutExtension.ToString(),
                                          datFile);
      }
    }

    foreach (var stageOrTrophyFile in stageFiles.Concat(trophyFiles)) {
      organizer.Add(new DatModelFileBundle {
          DatFile = stageOrTrophyFile,
      });
    }

    plFilesByNameWithoutExtension.TryGetValue("PlCo", out var plCoFile);

    // TODO: How to optimize this??
    foreach (var (plNameWithoutExtension, plFile) in
             plFilesByNameWithoutExtension) {
      if (!plFilesByNameWithoutExtension.TryGetValue(
              $"{plNameWithoutExtension}{ANIMATION_SUFFIX}",
              out var animationFile)) {
        continue;
      }

      var fighterFile = plFile;

      var plFilesStartingWithName =
          plFilesByNameWithoutExtension
              .Values
              .Where(otherPlFile => {
                var otherPlNameWithoutExtension =
                    otherPlFile.NameWithoutExtension;
                return otherPlNameWithoutExtension.StartsWith(
                           plNameWithoutExtension) &&
                       otherPlNameWithoutExtension.Length >
                       plNameWithoutExtension.Length;
              })
              .ToDictionary(file => file.NameWithoutExtension.ToString());

      foreach (var modelFile in
               plFilesStartingWithName
                   .Where(pair => !pair.Key.EndsWith(ANIMATION_SUFFIX) &&
                                  // PlKbCp<Fighter>.dat are copy-ability fighter data files, not models.
                                  !pair.Key.StartsWith("PlKbCp"))
                   .Select(pair => pair.Value)) {
        IFileHierarchyFile? kirbyCopyFile = null;
        var victimSuffix = MeleeCostumeUtil.TryGetKirbyCopyVictimSuffix(
            modelFile.NameWithoutExtension.ToString());
        if (victimSuffix != null) {
          plFilesByNameWithoutExtension.TryGetValue(
              $"PlKbCp{victimSuffix}",
              out kirbyCopyFile);
        }

        organizer.Add(new MeleeModelFileBundle {
            PrimaryDatFile = modelFile,
            AnimationDatFile = animationFile,
            FighterDatFile = fighterFile,
            PlCoDatFile = plCoFile,
            KirbyCopyDatFile = kirbyCopyFile,
        });
      }
    }
  }
}