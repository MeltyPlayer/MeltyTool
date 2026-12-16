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
  ///   hats) via DynamicBoneTables and shared PlyTaro animations via
  ///   CommonPartToPart (main.dol 0x8006fce4 / 0x80075028).
  /// </summary>
  public IEnumerable<(JObj jObj, LinkedList<FigaTreeTrack> trackNode)> MapTrackNodes(
      MeleeFighterKind? fighterKind,
      JObj[] jObjs,
      FigaTree figaTree,
      string? figaTreeName = null) {
    var trackNodes = figaTree.TrackNodes;
    if (fighterKind == null) {
      return jObjs.Zip(trackNodes);
    }

    var kindIdx = (int) fighterKind.Value;
    var partInfo = this.commonData_.PartInfos[kindIdx];
    var dynamicTable = this.commonData_.DynamicBoneTables[kindIdx];
    var groups = this.dynamicGroupsByKind_[kindIdx];

    var isCommonSkeletonAnim =
        figaTreeName?.StartsWith("PlyTaro_", StringComparison.Ordinal) ?? false;

    if (isCommonSkeletonAnim) {
      if (partInfo?.CommonPartToPart != null) {
        return MapCommonPartTrackNodes_(
            partInfo, dynamicTable, groups, jObjs, trackNodes);
      }
      return jObjs.Zip(trackNodes);
    }

    if (jObjs.Length == trackNodes.Count || partInfo == null) {
      return jObjs.Zip(trackNodes);
    }

    if (dynamicTable != null && groups != null) {
      var baseJObjCount =
          partInfo.PartToJoint.Length - (dynamicTable.Entries?.Length ?? 0);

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
    }

    if (figaTreeName == null &&
        partInfo.CommonPartToPart != null &&
        trackNodes.Count <= PlCoFighterPartInfo.COMMON_PART_COUNT) {
      return MapCommonPartTrackNodes_(
          partInfo, dynamicTable, groups, jObjs, trackNodes);
    }

    return jObjs.Zip(trackNodes);
  }

  private static IEnumerable<(JObj jObj, LinkedList<FigaTreeTrack> trackNode)>
      MapCommonPartTrackNodes_(
          PlCoFighterPartInfo partInfo,
          PlCoDynamicBoneTable? dynamicTable,
          IReadOnlyList<IReadOnlyList<byte>>? groups,
          JObj[] jObjs,
          LinkedList<LinkedList<FigaTreeTrack>> trackNodes) {
    var commonPartToPart = partInfo.CommonPartToPart!;
    var dynamicEntries = dynamicTable?.Entries;

    var baseModelJObjs = jObjs;
    HashSet<int>? dynamicPartIndices = null;
    if (dynamicEntries is { Length: > 0 } &&
        jObjs.Length < partInfo.PartToJoint.Length) {
      dynamicPartIndices = dynamicEntries.Select(e => (int) e.PartIndex).ToHashSet();
      var baseJObjCount = partInfo.PartToJoint.Length - dynamicEntries.Length;
      if (jObjs.Length > baseJObjCount && groups != null) {
        var skippedCopyIndices =
            FindUniqueGroupByLength_(groups, jObjs.Length - baseJObjCount);
        if (skippedCopyIndices != null) {
          baseModelJObjs =
              jObjs.Where((_, idx) => !skippedCopyIndices.Contains(idx))
                   .ToArray();
        }
      }
    }

    var commonPartIndex = 0;
    foreach (var trackNode in trackNodes) {
      if (commonPartIndex >= commonPartToPart.Length) {
        break;
      }

      var partIndex = commonPartToPart[commonPartIndex++];
      if (partIndex == 0xFF) {
        continue;
      }

      int targetJObjIndex = partIndex;
      if (dynamicPartIndices != null) {
        if (dynamicPartIndices.Contains(partIndex)) {
          continue;
        }
        var shifted = 0;
        foreach (var dynPartIndex in dynamicPartIndices) {
          if (dynPartIndex < partIndex) {
            shifted++;
          }
        }
        targetJObjIndex -= shifted;
      }

      if ((uint) targetJObjIndex < (uint) baseModelJObjs.Length) {
        yield return (baseModelJObjs[targetJObjIndex], trackNode);
      }
    }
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
