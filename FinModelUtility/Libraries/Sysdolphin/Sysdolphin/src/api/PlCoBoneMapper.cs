using fin.io;

using schema.binary;

using sysdolphin.schema;
using sysdolphin.schema.animation;
using sysdolphin.schema.melee;

namespace sysdolphin.api;

/// <summary>
///   Reads PlCo.dat ("ftLoadCommonData") and maps animation FigaTree track nodes
///   onto fighter model JObjs using SSBM's common part and dynamic bone tables.
/// </summary>
public sealed class PlCoBoneMapper {
  private readonly MeleeFighterCommonData commonData_;
  private readonly IReadOnlyList<IReadOnlyList<byte>>?[] dynamicGroupsByKind_;

  public PlCoBoneMapper(MeleeFighterCommonData commonData) {
    this.commonData_ = commonData;
    this.dynamicGroupsByKind_ = BuildDynamicGroupsByKind_(commonData);
  }

  public static PlCoBoneMapper? TryFromDatFile(IReadOnlyTreeFile plCoDatFile) {
    var dat = plCoDatFile.ReadNew<Dat>(Endianness.BigEndian);
    var commonData = dat.Subfiles
                        .SelectMany(s => s.GetRootNodesOfType<MeleeFighterCommonData>())
                        .FirstOrDefault();
    return commonData != null ? new PlCoBoneMapper(commonData) : null;
  }

  /// <summary>
  ///   Pairs each FigaTree track node with its target JObj for a given fighter.
  ///   Handles models with inline dynamic/copy-hat bones (such as Kirby copy
  ///   hats) by omitting the inserted CopyJObjIndex slots specified in PlCo.dat.
  /// </summary>
  public IEnumerable<(JObj jObj, LinkedList<FigaTreeTrack> trackNode)> MapTrackNodes(
      MeleeFighterKind? fighterKind,
      JObj[] jObjs,
      FigaTree figaTree) {
    var trackNodes = figaTree.TrackNodes;
    if (jObjs.Length == trackNodes.Count || fighterKind == null) {
      return jObjs.Zip(trackNodes);
    }

    var kindIdx = (int) fighterKind.Value;
    var partInfo = this.commonData_.PartInfos[kindIdx];
    var dynamicTable = this.commonData_.DynamicBoneTables[kindIdx];
    var groups = this.dynamicGroupsByKind_[kindIdx];
    if (partInfo == null || dynamicTable == null || groups == null) {
      return jObjs.Zip(trackNodes);
    }

    var baseJObjCount = partInfo.PartToJoint.Length - (dynamicTable.Entries?.Length ?? 0);

    // Base animation applied to a model with an inline dynamic hat group:
    // skip the dynamic CopyJObjIndex bones in jObjs.
    if (trackNodes.Count == baseJObjCount && jObjs.Length > baseJObjCount) {
      var skippedIndices = FindUniqueGroupByLength_(groups, jObjs.Length - baseJObjCount);
      if (skippedIndices != null) {
        return jObjs.Where((_, idx) => !skippedIndices.Contains(idx))
                    .Zip(trackNodes);
      }
    }

    // Dynamic-hat animation applied to a base-bone model:
    // skip the dynamic CopyJObjIndex tracks in FigaTree.
    if (jObjs.Length == baseJObjCount && trackNodes.Count > baseJObjCount) {
      var skippedIndices = FindUniqueGroupByLength_(groups, trackNodes.Count - baseJObjCount);
      if (skippedIndices != null) {
        return jObjs.Zip(
            trackNodes.Where((_, idx) => !skippedIndices.Contains(idx)));
      }
    }

    return jObjs.Zip(trackNodes);
  }

  private static IReadOnlyList<IReadOnlyList<byte>>?[] BuildDynamicGroupsByKind_(
      MeleeFighterCommonData commonData) {
    var result = new IReadOnlyList<IReadOnlyList<byte>>?[
        MeleeFighterCommonData.FIGHTER_KIND_COUNT];

    for (var i = 0; i < result.Length; ++i) {
      var entries = commonData.DynamicBoneTables[i]?.Entries;
      if (entries == null || entries.Length == 0) {
        continue;
      }

      var groups = new List<IReadOnlyList<byte>>();
      List<byte>? currentGroup = null;
      byte prevCopyIdx = 0;

      foreach (var entry in entries) {
        if (entry.CopyJObjIndex == 0xFF) {
          if (currentGroup is { Count: > 0 }) {
            groups.Add(currentGroup);
            currentGroup = null;
          }
          continue;
        }

        if (currentGroup == null || entry.CopyJObjIndex != prevCopyIdx + 1) {
          if (currentGroup is { Count: > 0 }) {
            groups.Add(currentGroup);
          }
          currentGroup = [entry.CopyJObjIndex];
        } else {
          currentGroup.Add(entry.CopyJObjIndex);
        }

        prevCopyIdx = entry.CopyJObjIndex;
      }

      if (currentGroup is { Count: > 0 }) {
        groups.Add(currentGroup);
      }

      if (groups.Count > 0) {
        result[i] = groups;
      }
    }

    return result;
  }

  private static HashSet<int>? FindUniqueGroupByLength_(
      IReadOnlyList<IReadOnlyList<byte>> groups,
      int length) {
    IReadOnlyList<byte>? match = null;
    foreach (var group in groups) {
      if (group.Count == length) {
        if (match != null) {
          return null;
        }
        match = group;
      }
    }

    return match != null ? match.Select(b => (int) b).ToHashSet() : null;
  }
}
