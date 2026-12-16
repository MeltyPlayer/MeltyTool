using fin.animation.keyframes;
using fin.model;
using fin.util.strings;

namespace sysdolphin.schema.melee;

/// <summary>
///   Computes default DObj visibility and per-animation MeshTracks for SSBM
///   fighters from ftData CostumeVisibilityLookupTable slots, subaction
///   events, and main.dol state tables (0x800749cc, 0x80074b6c, 0x803c1210).
/// </summary>
public static class MeleeModelVisibilityHelper {
  /// <summary>
  ///   Returns the default active LookupEntries index for a visibility slot,
  ///   or -1 when all entries in that slot are hidden by default.
  /// </summary>
  public static int GetDefaultSlotEntry(
      MeleeFighterKind? fighterKind,
      int costumeIndex,
      int slotIndex) {
    if (slotIndex < 0) {
      return 0;
    }

    return fighterKind switch {
        // 0x80110094 (Sheik): slot 0 -> 0, slot 1 -> -1
        MeleeFighterKind.SEAK => slotIndex == 1 ? -1 : 0,
        // 0x8014ebfc (Ganondorf): slot 0 -> 0, slot 1 -> -1
        MeleeFighterKind.GANON => slotIndex == 1 ? -1 : 0,
        // 0x8014eef8 (Roy): slots 0, 1 -> 0, slot 2 -> -1
        MeleeFighterKind.EMBLEM => slotIndex == 2 ? -1 : 0,
        // 0x8014a250 (Game & Watch): slots 0, 2, 3 -> 0, slots 1, 4..10 -> -1
        MeleeFighterKind.GAMEWATCH => slotIndex is 0 or 2 or 3 ? 0 : -1,
        // 0x8011b51c (Peach): slot 3 -> -1; costume 1 (Daisy) enables slot 5
        // and hides slots 1 & 6, other costumes enable slots 1 & 6 and hide 5.
        MeleeFighterKind.PEACH => slotIndex switch {
            3 => -1,
            1 or 6 => costumeIndex == 1 ? -1 : 0,
            5 => costumeIndex == 1 ? 0 : -1,
            _ => 0,
        },
        // 0x80149eac (Pichu): costumes 1..3 enable only matching accessory
        // slot 1..3; costume 0 hides all accessory slots 1..3.
        MeleeFighterKind.PICHU => slotIndex switch {
            >= 1 and <= 3 => costumeIndex == slotIndex ? 0 : -1,
            _ => 0,
        },
        _ => 0,
    };
  }

  /// <summary>
  ///   Returns DObj indices belonging only to LowPoly visibility slots (excluding
  ///   any DObj also referenced in HighPolySlots so models sharing HP/LP DObjs,
  ///   such as Wireframe Male/Female, keep their meshes).
  /// </summary>
  public static HashSet<byte> GetLowPolyOnlyDObjIndices(
      MeleeCostumeLookupTable? costumeVisibilityTable)
    => GetSlotOnlyDObjIndices(costumeVisibilityTable?.LowPolySlots,
                              costumeVisibilityTable?.HighPolySlots);

  /// <summary>
  ///   Returns DObj indices belonging only to <paramref name="candidateSlots"/>
  ///   and not referenced in <paramref name="highPolySlots"/>.
  /// </summary>
  public static HashSet<byte> GetSlotOnlyDObjIndices(
      IReadOnlyList<MeleeLookupTable>? candidateSlots,
      IReadOnlyList<MeleeLookupTable>? highPolySlots) {
    var result = new HashSet<byte>();
    foreach (var slot in candidateSlots ?? []) {
      AddAllSlotByteEntries_(slot, result);
    }

    if (result.Count == 0) {
      return result;
    }

    foreach (var slot in highPolySlots ?? []) {
      var entries = slot.LookupEntries;
      if (entries == null) {
        continue;
      }

      foreach (var entry in entries) {
        foreach (var byteEntry in entry.ByteEntries) {
          result.Remove(byteEntry);
        }
      }
    }

    return result;
  }

  /// <summary>
  ///   Returns HighPoly DObj indices that are hidden by default at fighter
  ///   spawn (entries not matching the slot's default entry, or slots set to
  ///   -1 such as weapons/items).
  /// </summary>
  public static HashSet<byte> GetDefaultHiddenHighPolyDObjIndices(
      MeleeFighterKind? fighterKind,
      int costumeIndex,
      MeleeCostumeLookupTable? costumeVisibilityTable) {
    var hidden = new HashSet<byte>();
    var slots = costumeVisibilityTable?.HighPolySlots;
    if (slots == null) {
      return hidden;
    }

    var visible = new HashSet<byte>();
    for (var slotIndex = 0; slotIndex < slots.Count; ++slotIndex) {
      var entries = slots[slotIndex].LookupEntries;
      if (entries == null) {
        continue;
      }

      var defaultEntry =
          GetDefaultSlotEntry(fighterKind, costumeIndex, slotIndex);
      for (var entryIndex = 0; entryIndex < entries.Length; ++entryIndex) {
        var byteEntries = entries[entryIndex].ByteEntries;
        if (entryIndex == defaultEntry) {
          foreach (var b in byteEntries) {
            visible.Add(b);
          }
        } else {
          foreach (var b in byteEntries) {
            hidden.Add(b);
          }
        }
      }
    }

    hidden.ExceptWith(visible);
    return hidden;
  }

  public static HashSet<byte> GetDefaultHiddenKirbyCopyDObjIndices(
      MeleeKirbyCopyData kirbyCopyData) {
    var hidden = new HashSet<byte>();
    var entries = kirbyCopyData.HighPoly?.LookupEntries;
    if (entries is not { Length: > 1 }) {
      return hidden;
    }

    var visible = new HashSet<byte>(entries[0].ByteEntries);
    for (var i = 1; i < entries.Length; ++i) {
      foreach (var b in entries[i].ByteEntries) {
        if (!visible.Contains(b)) {
          hidden.Add(b);
        }
      }
    }

    return hidden;
  }

  private static ReadOnlySpan<byte> KIRBY_STONE_TRANSFORM_MASK_ => [
      0, 1, 0, 0, 0, 0, 1, 1, 0, 0, 0, 1, 1, 1, 0, 0, 1, 1, 1, 1, 0, 1, 1,
  ];

  // main.dol 0x803cb4ec: { 0, 2, 3, 4, 5, 6 } — entries 2..6 in PlKb slot 0.
  private static readonly int[] KIRBY_STONE_SLOT_ENTRIES_ = [2, 3, 4, 5, 6];

  public static Dictionary<string, IReadOnlyList<ModelPartVisibilityEvent>>
      BuildVisibilityEventsByActionName(
          MeleeFighterKind? fighterKind,
          MeleeFighterData? fighterData) {
    var result =
        new Dictionary<string, IReadOnlyList<ModelPartVisibilityEvent>>(
            StringComparer.Ordinal);
    if (fighterData == null) {
      return result;
    }

    var variantsByShortName =
        new Dictionary<string, List<IReadOnlyList<ModelPartVisibilityEvent>>>(
            StringComparer.Ordinal);
    foreach (var action in fighterData.FighterActions.Concat(
                 fighterData.DemoActions)) {
      if (action.Name == null || action.VisibilityEvents.Count == 0) {
        continue;
      }

      var shortName = ExtractShortActionName(action.Name);
      if (!variantsByShortName.TryGetValue(shortName, out var variants)) {
        variants = [];
        variantsByShortName[shortName] = variants;
      }
      variants.Add(action.VisibilityEvents);
    }

    foreach (var (shortName, variants) in variantsByShortName) {
      result[shortName] = variants.Count == 1
          ? variants[0]
          : MergeVariantEvents_(variants);
    }

    return result;
  }

  /// <summary>
  ///   Merges visibility scripts from multiple FighterAction rows sharing the
  ///   same animation name (e.g., Peach's AttackS4 golf club / pan / racket
  ///   variants) so all runtime options in a slot become visible together.
  /// </summary>
  private static IReadOnlyList<ModelPartVisibilityEvent> MergeVariantEvents_(
      IReadOnlyList<IReadOnlyList<ModelPartVisibilityEvent>> variants) {
    var slotEntriesByFrame =
        new SortedDictionary<int, Dictionary<int, List<int>>>();
    var globalEventsByFrame =
        new SortedDictionary<int, List<ModelPartVisibilityEvent>>();

    foreach (var variant in variants) {
      // Collapse sequential writes within a single variant at the same frame
      // before combining across variants.
      var finalSlotEntryInVariant = new Dictionary<(int frame, int slot), int>();
      foreach (var ev in variant) {
        switch (ev.Type) {
          case ModelPartEventType.SET:
            finalSlotEntryInVariant[(ev.Frame, ev.Slot)] = ev.Entry;
            break;
          case ModelPartEventType.RESET_ALL:
          case ModelPartEventType.CLEAR_ALL:
            if (!globalEventsByFrame.TryGetValue(ev.Frame, out var globals)) {
              globals = [];
              globalEventsByFrame[ev.Frame] = globals;
            }
            if (!globals.Contains(ev)) {
              globals.Add(ev);
            }
            break;
        }
      }

      foreach (var ((frame, slot), entry) in finalSlotEntryInVariant) {
        if (!slotEntriesByFrame.TryGetValue(frame, out var slotsAtFrame)) {
          slotsAtFrame = new Dictionary<int, List<int>>();
          slotEntriesByFrame[frame] = slotsAtFrame;
        }
        if (!slotsAtFrame.TryGetValue(slot, out var entries)) {
          entries = [];
          slotsAtFrame[slot] = entries;
        }
        if (!entries.Contains(entry)) {
          entries.Add(entry);
        }
      }
    }

    var merged = new List<ModelPartVisibilityEvent>();
    var allFrames = slotEntriesByFrame.Keys
                                      .Concat(globalEventsByFrame.Keys)
                                      .Distinct()
                                      .Order();
    foreach (var frame in allFrames) {
      if (globalEventsByFrame.TryGetValue(frame, out var globals)) {
        merged.AddRange(globals);
      }

      if (!slotEntriesByFrame.TryGetValue(frame, out var slotsAtFrame)) {
        continue;
      }

      foreach (var (slot, entries) in slotsAtFrame.OrderBy(kvp => kvp.Key)) {
        var positiveEntries = entries.Where(e => e >= 0).ToList();
        if (positiveEntries.Count == 0) {
          merged.Add(new ModelPartVisibilityEvent(
                         frame, ModelPartEventType.SET, slot, -1));
          continue;
        }

        merged.Add(new ModelPartVisibilityEvent(
                       frame, ModelPartEventType.SET, slot, positiveEntries[0]));
        for (var i = 1; i < positiveEntries.Count; ++i) {
          merged.Add(new ModelPartVisibilityEvent(
                         frame,
                         ModelPartEventType.ADD,
                         slot,
                         positiveEntries[i]));
        }
      }
    }

    return merged;
  }

  public static string ExtractShortActionName(string fullActionName)
    => fullActionName.Contains("Share_ACTION_", StringComparison.Ordinal)
        ? fullActionName.SubstringAfter("Share_ACTION_")
                        .SubstringUpTo("_figatree")
        : fullActionName.SubstringUpTo("_figatree");

  /// <summary>
  ///   Fallback visibility events for SSBM actions whose ModelPart switches are
  ///   driven by C state callbacks in main.dol rather than subaction bytecode.
  /// </summary>
  public static IReadOnlyList<ModelPartVisibilityEvent>?
      TryGetHardcodedActionVisibilityEvents(
          MeleeFighterKind? fighterKind,
          string shortActionName) {
    switch (fighterKind) {
      // 0x803cf00c / 0x803d3834 -> 0x80135780 (Bowser / Giga Bowser SpecialHi)
      case MeleeFighterKind.KOOPA or MeleeFighterKind.GKOOPA
          when shortActionName is "SpecialHi" or "SpecialAirHi":
        return [new ModelPartVisibilityEvent(0, ModelPartEventType.SET, 0, 1)];
      // 0x8012f0dc (Yoshi SpecialSLoop / Egg Roll)
      case MeleeFighterKind.YOSHI
          when shortActionName is "SpecialSLoop" or "SpecialAirSLoop":
        return [new ModelPartVisibilityEvent(0, ModelPartEventType.SET, 0, 1)];
      // 0x8012eb48 + table 0x803ced48 (Yoshi SpecialSStart egg flicker)
      case MeleeFighterKind.YOSHI
          when shortActionName is "SpecialSStart" or "SpecialAirSStart":
        return [
            new(0, ModelPartEventType.SET, 0, 0),
            new(1, ModelPartEventType.SET, 0, 1),
            new(2, ModelPartEventType.SET, 0, 0),
            new(5, ModelPartEventType.SET, 0, 1),
            new(7, ModelPartEventType.SET, 0, 0),
            new(9, ModelPartEventType.SET, 0, 1),
            new(12, ModelPartEventType.SET, 0, 0),
            new(13, ModelPartEventType.SET, 0, 1),
        ];
      // 0x800f331c / 0x800f346c + tables 0x803cb490 & 0x803cb4ec (Kirby Stone)
      case MeleeFighterKind.KIRBY
          when shortActionName is "SpecialLw2" or "SpecialAirLw2":
        return BuildKirbyStoneActiveEvents_(0);
      case MeleeFighterKind.KIRBY
          when shortActionName is "SpecialLw1" or "SpecialAirLw1":
        return BuildKirbyStoneTransformEvents_(
            shortActionName is "SpecialAirLw1" ? 8 : 2);
      // 0x8014cdc0 (Game & Watch ftGw_SpecialLw enables bucket slot 5=2;
      // Catch/Shoot additionally enable oil level slots 6, 7, 8 = 0).
      case MeleeFighterKind.GAMEWATCH
          when shortActionName is "SpecialLw" or "SpecialAirLw":
        return [new(0, ModelPartEventType.SET, 5, 2)];
      case MeleeFighterKind.GAMEWATCH
          when shortActionName is "SpecialLwCatch"
                               or "SpecialAirLwCatch"
                               or "SpecialLwShoot"
                               or "SpecialAirLwShoot":
        return [
            new(0, ModelPartEventType.SET, 5, 2),
            new(0, ModelPartEventType.SET, 6, 0),
            new(0, ModelPartEventType.SET, 7, 0),
            new(0, ModelPartEventType.SET, 8, 0),
        ];
      default:
        return null;
    }
  }

  private static IReadOnlyList<ModelPartVisibilityEvent>
      BuildKirbyStoneActiveEvents_(int frame) {
    var events = new List<ModelPartVisibilityEvent>(
        KIRBY_STONE_SLOT_ENTRIES_.Length + 1);
    events.Add(new(frame, ModelPartEventType.SET, 0, KIRBY_STONE_SLOT_ENTRIES_[0]));
    for (var i = 1; i < KIRBY_STONE_SLOT_ENTRIES_.Length; ++i) {
      events.Add(
          new(frame, ModelPartEventType.ADD, 0, KIRBY_STONE_SLOT_ENTRIES_[i]));
    }
    events.Add(new(frame, ModelPartEventType.SET, 1, -1));
    return events;
  }

  private static IReadOnlyList<ModelPartVisibilityEvent>
      BuildKirbyStoneTransformEvents_(int startFrame) {
    var events = new List<ModelPartVisibilityEvent>();
    var mask = KIRBY_STONE_TRANSFORM_MASK_;
    byte prev = 0;
    for (var i = 0; i < mask.Length; ++i) {
      var next = mask[i];
      if (next == prev) {
        continue;
      }
      var frame = startFrame + i - 1;
      if (next != 0) {
        events.AddRange(BuildKirbyStoneActiveEvents_(frame));
      } else {
        events.Add(new(frame, ModelPartEventType.SET, 0, 0));
        events.Add(new(frame, ModelPartEventType.SET, 1, 0));
      }
      prev = next;
    }
    return events;
  }

  public static void ApplyActionVisibilityToAnimation(
      MeleeFighterKind? fighterKind,
      int costumeIndex,
      MeleeCostumeLookupTable? costumeVisibilityTable,
      IReadOnlySet<byte>? hiddenDObjIndices,
      IReadOnlyDictionary<byte, IMesh> finMeshByDObjIndex,
      IReadOnlyList<ModelPartVisibilityEvent> events,
      IModelAnimation finAnimation) {
    var slots = costumeVisibilityTable?.HighPolySlots;
    if (slots == null || slots.Count == 0 || events.Count == 0) {
      return;
    }

    var trackedDObjs = new HashSet<byte>();
    foreach (var slot in slots) {
      AddAllSlotByteEntries_(slot, trackedDObjs);
    }
    trackedDObjs.RemoveWhere(b => !finMeshByDObjIndex.ContainsKey(b));
    if (trackedDObjs.Count == 0) {
      return;
    }

    var activeEntriesBySlot = new HashSet<int>[slots.Count];
    for (var s = 0; s < slots.Count; ++s) {
      activeEntriesBySlot[s] = [];
      var defaultEntry = GetDefaultSlotEntry(fighterKind, costumeIndex, s);
      if (defaultEntry >= 0) {
        activeEntriesBySlot[s].Add(defaultEntry);
      }
    }

    var initialVisible = new Dictionary<byte, bool>(trackedDObjs.Count);
    var currentVisible = new Dictionary<byte, bool>(trackedDObjs.Count);
    foreach (var b in trackedDObjs) {
      var isVis = !(hiddenDObjIndices?.Contains(b) ?? false);
      initialVisible[b] = isVis;
      currentVisible[b] = isVis;
    }

    var changesByDObj = new Dictionary<byte, List<(int frame, bool isVisible)>>();
    var visibleScratch = new HashSet<byte>();

    foreach (var frameGroup in events
                               .OrderBy(e => e.Frame)
                               .GroupBy(e => e.Frame)) {
      foreach (var ev in frameGroup) {
        switch (ev.Type) {
          case ModelPartEventType.SET:
            if (ev.Slot >= 0 && ev.Slot < activeEntriesBySlot.Length) {
              activeEntriesBySlot[ev.Slot].Clear();
              if (ev.Entry >= 0) {
                activeEntriesBySlot[ev.Slot].Add(ev.Entry);
              }
            }
            break;
          case ModelPartEventType.ADD:
            if (ev.Slot >= 0 &&
                ev.Slot < activeEntriesBySlot.Length &&
                ev.Entry >= 0) {
              activeEntriesBySlot[ev.Slot].Add(ev.Entry);
            }
            break;
          case ModelPartEventType.RESET_ALL:
            for (var s = 0; s < activeEntriesBySlot.Length; ++s) {
              activeEntriesBySlot[s].Clear();
              var defaultEntry =
                  GetDefaultSlotEntry(fighterKind, costumeIndex, s);
              if (defaultEntry >= 0) {
                activeEntriesBySlot[s].Add(defaultEntry);
              }
            }
            break;
          case ModelPartEventType.CLEAR_ALL:
            foreach (var activeSet in activeEntriesBySlot) {
              activeSet.Clear();
            }
            break;
        }
      }

      visibleScratch.Clear();
      for (var s = 0; s < slots.Count; ++s) {
        var entries = slots[s].LookupEntries;
        if (entries == null) {
          continue;
        }

        foreach (var activeEntry in activeEntriesBySlot[s]) {
          if (activeEntry < 0 || activeEntry >= entries.Length) {
            continue;
          }

          foreach (var b in entries[activeEntry].ByteEntries) {
            visibleScratch.Add(b);
          }
        }
      }

      foreach (var b in trackedDObjs) {
        var newVis = visibleScratch.Contains(b);
        if (newVis != currentVisible[b]) {
          currentVisible[b] = newVis;
          if (!changesByDObj.TryGetValue(b, out var list)) {
            list = [];
            changesByDObj[b] = list;
          }
          list.Add((frameGroup.Key, newVis));
        }
      }
    }

    foreach (var (dObjIndex, keyframes) in changesByDObj) {
      var mesh = finMeshByDObjIndex[dObjIndex];
      var meshTracks = finAnimation.AddMeshTracks(mesh);
      if (keyframes[0].frame > 0) {
        meshTracks.DisplayStates.Add(
            new Keyframe<MeshDisplayState>(
                0,
                initialVisible[dObjIndex]
                    ? MeshDisplayState.VISIBLE
                    : MeshDisplayState.HIDDEN));
      }

      foreach (var (frame, isVisible) in keyframes) {
        meshTracks.DisplayStates.Add(
            new Keyframe<MeshDisplayState>(
                frame,
                isVisible
                    ? MeshDisplayState.VISIBLE
                    : MeshDisplayState.HIDDEN));
      }
    }
  }

  private static void AddAllSlotByteEntries_(
      MeleeLookupTable slot,
      HashSet<byte> indices) {
    foreach (var entry in slot.LookupEntries ?? []) {
      foreach (var b in entry.ByteEntries) {
        indices.Add(b);
      }
    }
  }
}

