namespace sysdolphin.schema.melee;

public static class MeleeCostumeUtil {
  /// <summary>
  ///   Costume visibility table indices from fighter tables in SSBM main.dol
  ///   (0x803cd290 PlPe, 0x803ce2a0 PlPk, 0x803d23b4 PlPc). Only Peach, Pikachu,
  ///   and Pichu define distinct non-zero entries in CostumeVisibilityLookupTable.
  /// </summary>
  private static readonly IReadOnlyDictionary<MeleeFighterKind, string[]>
      costumeSuffixesByKind_ = new Dictionary<MeleeFighterKind, string[]> {
          [MeleeFighterKind.PEACH] = ["Nr", "Ye", "Wh", "Bu", "Gr"],
          [MeleeFighterKind.PIKACHU] = ["Nr", "Re", "Bu", "Gr"],
          [MeleeFighterKind.PICHU] = ["Nr", "Re", "Bu", "Gr"],
      };

  public static int GetCostumeIndex(string datNameWithoutExtension) {
    var kind = MeleeFighterKindExtensions.TryFromDatName(datNameWithoutExtension);
    if (kind == null ||
        datNameWithoutExtension.Length < 6 ||
        !costumeSuffixesByKind_.TryGetValue(kind.Value, out var suffixes)) {
      return 0;
    }

    var suffix = datNameWithoutExtension.Substring(4, 2);
    var idx = Array.FindIndex(
        suffixes,
        s => s.Equals(suffix, StringComparison.OrdinalIgnoreCase));
    return idx >= 0 ? idx : 0;
  }

  /// <summary>
  ///   Extracts the victim fighter suffix from a Kirby copy hat model filename
  ///   (e.g. "PlKbYeCpMt" -> "Mt"), or null if the file is not a copy hat model.
  /// </summary>
  public static string? TryGetKirbyCopyVictimSuffix(
      string datNameWithoutExtension) {
    if (!datNameWithoutExtension.StartsWith("PlKb",
                                            StringComparison.OrdinalIgnoreCase)) {
      return null;
    }

    var cpIndex = datNameWithoutExtension.IndexOf(
        "Cp",
        4,
        StringComparison.OrdinalIgnoreCase);
    if (cpIndex <= 4 || cpIndex + 2 >= datNameWithoutExtension.Length) {
      return null;
    }

    return datNameWithoutExtension[(cpIndex + 2)..];
  }
}

