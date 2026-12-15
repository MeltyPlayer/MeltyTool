using System;
using System.Collections.Generic;
using System.Linq;

using gdl.schema.anim;

namespace gdl.api;

/// <summary>
///   Explicit composite-animation table for Gauntlet Dark Legacy (GameCube).
///
///   <para>
///     In the original <c>ANIM.PS2</c> data (<see cref="ATreeSequence" />),
///     animation sequences contain no chaining or pairing metadata—every
///     sequence entry stores only its name, frame count, frame rate, loop flag,
///     and effect metadata. Multi-part and mesh-flipbook animations are matched
///     at runtime in <c>main.dol</c>:
///   </para>
///   <list type="bullet">
///     <item>
///       <description>
///         <c>0x80126C68..0x80126EBC</c>: Player animation name lookup table
///         (149 entries, indices <c>0..148</c>), bound at <c>0x8007B118</c>
///         via mapper <c>0x800ADD24</c> (<c>0x80010D84</c> name search) into
///         the player slot table at <c>player + 0x210</c>.
///       </description>
///     </item>
///     <item>
///       <description>
///         <c>0x80126EC0..0x80126F44</c>: Monster animation name lookup table
///         (33 entries, indices <c>0..32</c>), bound at
///         <c>0x80050750</c>/<c>0x80050768</c> via <c>0x800ADD24</c> into
///         the monster slot table at <c>monster + 0xD4</c>.
///       </description>
///     </item>
///     <item>
///       <description>
///         <c>0x800AC068</c> (with switch jump tables at <c>0x80127540</c>,
///         <c>0x80127384</c>, and <c>0x80127174</c>) and locomotion/combat
///         callers of <c>0x800DFA3C</c> (<c>0x800DF764..0x800E0BA8</c>):
///         hard-coded player animation transition state machines chaining
///         alternating locomotion halves, multi-stage attacks/throws/magic,
///         and recovery animations.
///       </description>
///     </item>
///     <item>
///       <description>
///         <c>0x8004F890</c> (jump table <c>0x8011C1D4</c>) and monster
///         state callers across <c>0x8004E000..0x80054000</c> (e.g.
///         <c>0x8004EE58</c>, <c>0x8004F094</c>, <c>0x800509A0</c>):
///         hard-coded monster animation transitions using the monster table.
///       </description>
///     </item>
///     <item>
///       <description>
///         <c>0x8000EB70..0x8000ED70</c> and <c>0x8000F2D8..0x8000F450</c>
///         (along with <c>0x80010EE0</c>/<c>0x800133A0</c>):
///         <see cref="ANodeInfo" /> entries with
///         <see cref="AnimType.OBJ_ANIM" /> (<c>2</c>, checked at
///         <c>0x8000EBF0</c>) read <see cref="ObjectAnimation" /> (<c>0x28</c>
///         bytes each) from <see cref="ATreeHeader.ObjectAnimationHeader" />
///         (<c>ATreeHeader + 0x08</c>) indexed 1-to-1 by the active
///         <see cref="ATreeSequence" /> index (<c>0x0e(r27)</c>). For example,
///         Chimera's <c>BITE</c> (<c>[6]</c>), <c>FIRE</c> (<c>[7]</c>), and
///         <c>DEATH</c> (<c>[14]</c>) simultaneously drive
///         <c>BITE6F02</c> (<c>[6]</c>), <c>FIREBREATHE7F01</c> (<c>[7]</c>),
///         and <c>DEATH14F002</c> (<c>[14]</c>) on the <c>OANIM</c> node—the
///         trailing sequence index digits before <c>'F'</c> are not separate
///         table lookups in <c>main.dol</c>.
///       </description>
///     </item>
///   </list>
/// </summary>
// TODO: Migrate composite entries to Fin composite sub-animation sequences when supported.
public static class GdlCompositeAnimationTable {
  public sealed record Entry(
      string Name,
      IReadOnlyList<string> PartNames,
      bool Loop);

  public sealed record ResolvedAnimation(
      string Name,
      IReadOnlyList<int> HeaderIndices,
      int TargetFrameRate,
      int[] PartFrameScales,
      bool Loop);

  public sealed record ResolvedObjectAnimationPart(
      int PartIndex,
      ObjectAnimation ObjectAnimation,
      string MeshNamePrefix);

  private const int MAX_LCM_FRAME_RATE_ = 240;
  private const int FALLBACK_MIXED_FRAME_RATE_ = 60;

  /// <summary>
  ///   Explicit composite animation definitions derived from the player
  ///   (<c>0x80126C68</c>) and monster (<c>0x80126EC0</c>) name tables and
  ///   their state transitions in <c>main.dol</c>.
  /// </summary>
  public static IReadOnlyList<Entry> Entries { get; } = [
      // Alternating 2-part locomotion loops (0x800AC53C..0x800AC5C8, 0x800E0094..0x800E0ACC)
      new("WALK", ["WALK1", "WALK2"], Loop: true),
      new("RUN", ["RUN1", "RUN2"], Loop: true),

      // Alternating 2-part strafe walk loops (0x800AC2C4..0x800AC380)
      new("STRAFE_WLKF", ["STRAFE_WLKF1", "STRAFE_WLKF2"], Loop: true),
      new("STRAFE_WLKB", ["STRAFE_WLKB1", "STRAFE_WLKB2"], Loop: true),
      new("STRAFE_WLKL", ["STRAFE_WLKL1", "STRAFE_WLKL2"], Loop: true),
      new("STRAFE_WLKR", ["STRAFE_WLKR1", "STRAFE_WLKR2"], Loop: true),

      // Alternating 2-part strafe attack loops (0x800AC384..0x800AC520, 0x800ACC84)
      new("STRAFE_ATKF", ["STRAFE_ATKF1", "STRAFE_ATKF2"], Loop: true),
      new("STRAFE_ATKB", ["STRAFE_ATKB1", "STRAFE_ATKB2"], Loop: true),
      new("STRAFE_ATKL", ["STRAFE_ATKL1", "STRAFE_ATKL2"], Loop: true),
      new("STRAFE_ATKR", ["STRAFE_ATKR1", "STRAFE_ATKR2"], Loop: true),

      // Player idle, defend, deathgrab, knockdown recovery (0x800AC264, 0x800AC2A8, 0x800ACE64..0x800ACF2C)
      new("IDLE2", ["IDLE2", "IDLE2_LOOP"], Loop: false),
      new("DEFEND", ["DEFEND1", "DEFEND2", "DEFENDR"], Loop: false),
      new("DEATHGRAB", ["DEATHGRABS", "DEATHGRAB", "DEATHGRABR"], Loop: false),
      new("FALLDOWN", ["FALLDOWN", "GETUP"], Loop: false),
      new("FALLFRNT", ["FALLFRNT", "GETUP2"], Loop: false),
      new("FLYUP", ["FLYUP", "GETUP"], Loop: false),

      // Player strike + return / multi-stage action chains (0x800AC634..0x800ACDD4)
      new("ATTSLOW1", ["ATTSLOW1", "ATTSLOW1R"], Loop: false),
      new("ATTPWRACLOSE", ["ATTPWRACLOSE", "ATTPWRACLOSER"], Loop: false),
      new("ATTPWRAMED", ["ATTPWRAMED", "ATTPWRAMEDR"], Loop: false),
      new("ATTPWRALOW", ["ATTPWRALOW", "ATTPWRALOWR"], Loop: false),
      new("ATTPWRATHROW", ["ATTPWRATHROW", "ATTPWRATHROWR"], Loop: false),
      new("ATTQUICK2", ["ATTQUICK2", "ATTQUICK2R"], Loop: false),
      new("ATTQUICK3", ["ATTQUICK3", "ATTQUICK3R"], Loop: false),
      new("ATTQ3RIGHT", ["ATTQ3RIGHT", "ATTQ3RIGHTR"], Loop: false),
      new("ATTQ2RIGHT", ["ATTQ2RIGHT", "ATTQ2RIGHTR"], Loop: false),
      new("ATTQ3LEFT", ["ATTQ3LEFT", "ATTQ3LEFTR"], Loop: false),
      new("ATTQ2LEFT", ["ATTQ2LEFT", "ATTQ2LEFTR"], Loop: false),
      new("ATTQ2180", ["ATTQ2180", "ATTQ2180R"], Loop: false),
      new("ATTQ3180", ["ATTQ3180", "ATTQ3180R"], Loop: false),
      new("ATTQ2180L", ["ATTQ2180L", "ATTQ2180LR"], Loop: false),
      new("ATTQ3180L", ["ATTQ3180L", "ATTQ3180LR"], Loop: false),
      new("ATT360", ["ATT360", "ATT360R"], Loop: false),
      new("ATTSTEP2", ["ATTSTEP2", "ATTSTEP2R"], Loop: false),
      new("ATTSTEP3", ["ATTSTEP3", "ATTSTEP3R"], Loop: false),
      // 0x80126C68[67..68] defines ATTQ3TOSTEP1/R; character ATrees also ship ATTQ2TOSTEP1/R.
      new("ATTQ3TOSTEP1", ["ATTQ3TOSTEP1", "ATTQ3TOSTEP1R"], Loop: false),
      new("ATTQ2TOSTEP1", ["ATTQ2TOSTEP1", "ATTQ2TOSTEP1R"], Loop: false),
      new("ATTWALK2", ["ATTWALK2", "ATTWALK2R"], Loop: false),
      new("ATTLOW", ["ATTLOW1", "ATTLOW2", "ATTLOWR"], Loop: false),
      new("ATTLOWK", ["ATTLOWK", "ATTLOWKR"], Loop: false),
      new("COMBOACT", ["COMBOACT1", "COMBOACT2", "COMBOACT3"], Loop: false),
      new("COMBOWAR", ["COMBOWAR1", "COMBOWAR2", "COMBOWAR3"], Loop: false),
      new("COMBODWF", ["COMBODWF1", "COMBODWF2", "COMBODWF3"], Loop: false),
      new("THROW1", ["THROW1S", "THROW1", "THROW1R"], Loop: false),
      new("THROW2", ["THROW2S", "THROW2", "THROW2R"], Loop: false),
      // Left/right alternating arms in 0x80126C68[103..106] (ATTFIREL/LR, ATTFIRER/RR)
      new("ATTFIREL", ["ATTFIREL", "ATTFIRELR"], Loop: false),
      new("ATTFIRER", ["ATTFIRER", "ATTFIRERR"], Loop: false),
      new("SSHOT", ["SSHOT1", "SSHOT2", "SSHOTR"], Loop: false),
      new("ATTBREATHE", ["ATTBREATHE", "ATTBREATHER"], Loop: false),
      new("ATTCHOP", ["ATTCHOP", "ATTCHOPR"], Loop: false),
      new("MAGIC", ["MAGICS", "MAGICR"], Loop: false),
      new("THROWPOTION", ["THROWPOTIONS", "THROWPOTIONR"], Loop: false),

      // Monster multi-part chains from 0x80126EC0[8..26]
      new("READY_TO_WALK", ["READYTOWALK", "WALK", "WALKTOREADY"], Loop: false),
      new("ATTACK1", ["ATTACK1", "ATTACK1R"], Loop: false),
      new("ATTACK2", ["ATTACK2", "ATTACK2R"], Loop: false),
      new("ATTACK3", ["ATTACK3", "ATTACK3R"], Loop: false),
      new("ATTACK4", ["ATTACK4", "ATTACK4R"], Loop: false),
      new("ATTACK5", ["ATTACK5", "ATTACK5R"], Loop: false),
      new("THROW", ["THROW1", "THROW2", "THROWF"], Loop: false),
  ];

  /// <summary>
  ///   Builds the logical animations for a model's <paramref name="headers" />,
  ///   combining matched entries from <see cref="Entries" /> and omitting their
  ///   constituent child sequences.
  /// </summary>
  public static IReadOnlyList<ResolvedAnimation> BuildLogicalAnimations(
      IReadOnlyList<ATreeSequence> headers) {
    var headerIndicesByName = new Dictionary<string, int>(headers.Count);
    for (var i = 0; i < headers.Count; ++i) {
      headerIndicesByName.TryAdd(headers[i].Name, i);
    }

    var consumedHeaderIndices = new HashSet<int>();
    var compositeAnimations = new List<ResolvedAnimation>();

    foreach (var entry in Entries) {
      if (!TryResolveParts_(entry.PartNames, headerIndicesByName, out var partIndices)) {
        continue;
      }

      if (headerIndicesByName.TryGetValue(entry.Name, out var existingIndex) &&
          !partIndices.Contains(existingIndex)) {
        continue;
      }

      foreach (var idx in partIndices) {
        consumedHeaderIndices.Add(idx);
      }

      var partHeaders = partIndices.Select(idx => headers[idx]).ToArray();
      var (targetRate, partScales) = ComputePartTiming_(partHeaders);
      var loop = entry.Loop || partHeaders[^1].Loop;

      compositeAnimations.Add(new ResolvedAnimation(
                                  entry.Name,
                                  partIndices,
                                  targetRate,
                                  partScales,
                                  loop));
    }

    var result = new List<ResolvedAnimation>(
        headers.Count - consumedHeaderIndices.Count + compositeAnimations.Count);

    for (var i = 0; i < headers.Count; ++i) {
      if (consumedHeaderIndices.Contains(i)) {
        continue;
      }

      var header = headers[i];
      result.Add(new ResolvedAnimation(
                     header.Name,
                     [i],
                     header.FrameRate,
                     [1],
                     header.Loop));
    }

    result.AddRange(compositeAnimations);
    return result;
  }

  /// <summary>
  ///   Resolves the <see cref="AnimType.OBJ_ANIM" /> flipbook entries paired by
  ///   sequence index with <paramref name="animation" /> on <paramref name="atree" />
  ///   (mirroring <c>main.dol</c> @ <c>0x8000F2D8</c>).
  /// </summary>
  public static IEnumerable<ResolvedObjectAnimationPart>
      ResolveObjectAnimationsForLogicalAnimation(
          ATreeHeader atree,
          ResolvedAnimation animation) {
    var objAnimsByBone = atree.ObjectAnimationHeader
                              .ObjectAnimationSequencesByBone;
    foreach (var bone in objAnimsByBone.Keys) {
      var boneObjAnims = objAnimsByBone[bone];
      for (var p = 0; p < animation.HeaderIndices.Count; ++p) {
        var seqIdx = animation.HeaderIndices[p];
        if ((uint) seqIdx >= (uint) boneObjAnims.Count) {
          continue;
        }

        var objAnim = boneObjAnims[seqIdx];
        if (!TrySplitObjectAnimationMeshName(
                objAnim.Name,
                out var meshNamePrefix,
                out _,
                out _)) {
          continue;
        }

        yield return new ResolvedObjectAnimationPart(p, objAnim, meshNamePrefix);
      }
    }
  }

  public static bool TrySplitObjectAnimationMeshName(
      string objAnimMeshName,
      out string prefix,
      out int lengthOfIndex,
      out int firstIndex) {
    var indexOfFMarker = objAnimMeshName.LastIndexOf('F');
    if (indexOfFMarker <= 0) {
      prefix = "";
      lengthOfIndex = 0;
      firstIndex = 0;
      return false;
    }

    prefix = objAnimMeshName[..indexOfFMarker];
    lengthOfIndex = objAnimMeshName.Length - 1 - indexOfFMarker;
    return int.TryParse(objAnimMeshName[(indexOfFMarker + 1)..], out firstIndex);
  }

  private static bool TryResolveParts_(
      IReadOnlyList<string> partNames,
      Dictionary<string, int> headerIndicesByName,
      out int[] indices) {
    indices = new int[partNames.Count];
    for (var i = 0; i < partNames.Count; ++i) {
      if (!headerIndicesByName.TryGetValue(partNames[i], out var idx)) {
        return false;
      }
      indices[i] = idx;
    }
    return true;
  }

  private static (int targetRate, int[] scales) ComputePartTiming_(
      ATreeSequence[] partHeaders) {
    var distinctRates = partHeaders
                        .Select(h => (int) h.FrameRate)
                        .Where(r => r > 0)
                        .Distinct()
                        .ToArray();
    if (distinctRates.Length == 0) {
      return (30, partHeaders.Select(_ => 1).ToArray());
    }

    if (distinctRates.Length == 1) {
      return (distinctRates[0], partHeaders.Select(_ => 1).ToArray());
    }

    var targetRate = distinctRates[0];
    for (var i = 1; i < distinctRates.Length; ++i) {
      targetRate = Lcm_(targetRate, distinctRates[i]);
      if (targetRate > MAX_LCM_FRAME_RATE_) {
        targetRate = FALLBACK_MIXED_FRAME_RATE_;
        break;
      }
    }

    var scales = new int[partHeaders.Length];
    for (var i = 0; i < partHeaders.Length; ++i) {
      var rate = (int) partHeaders[i].FrameRate;
      scales[i] = rate > 0
          ? Math.Max(1, (int) MathF.Round((float) targetRate / rate))
          : 1;
    }

    return (targetRate, scales);
  }

  private static int Lcm_(int a, int b) => a / Gcd_(a, b) * b;

  private static int Gcd_(int a, int b) {
    while (b != 0) {
      (a, b) = (b, a % b);
    }
    return a;
  }
}
