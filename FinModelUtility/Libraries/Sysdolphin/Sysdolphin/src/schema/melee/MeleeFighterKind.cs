namespace sysdolphin.schema.melee;

/// <summary>
///   Fighter kind indices from SSBM main.dol (fighter data table at 0x803c1f40),
///   matching the 33 entries in PlCo.dat's fighter tables.
/// </summary>
public enum MeleeFighterKind {
  MARIO = 0,
  FOX = 1,
  CAPTAIN = 2,
  DONKEY = 3,
  KIRBY = 4,
  KOOPA = 5,
  LINK = 6,
  SEAK = 7,
  NESS = 8,
  PEACH = 9,
  POPO = 10,
  NANA = 11,
  PIKACHU = 12,
  SAMUS = 13,
  YOSHI = 14,
  PURIN = 15,
  MEWTWO = 16,
  LUIGI = 17,
  MARS = 18,
  ZELDA = 19,
  CLINK = 20,
  DRMARIO = 21,
  FALCO = 22,
  PICHU = 23,
  GAMEWATCH = 24,
  GANON = 25,
  EMBLEM = 26,
  MASTERHAND = 27,
  CRAZYHAND = 28,
  BOY = 29,
  GIRL = 30,
  GKOOPA = 31,
  SANDBAG = 32,
}

public static class MeleeFighterKindExtensions {
  private static readonly IReadOnlyDictionary<string, MeleeFighterKind>
      kindByPrefix_ = new Dictionary<string, MeleeFighterKind>(
          StringComparer.OrdinalIgnoreCase) {
          ["PlMr"] = MeleeFighterKind.MARIO,
          ["PlFx"] = MeleeFighterKind.FOX,
          ["PlCa"] = MeleeFighterKind.CAPTAIN,
          ["PlDk"] = MeleeFighterKind.DONKEY,
          ["PlKb"] = MeleeFighterKind.KIRBY,
          ["PlKp"] = MeleeFighterKind.KOOPA,
          ["PlLk"] = MeleeFighterKind.LINK,
          ["PlSk"] = MeleeFighterKind.SEAK,
          ["PlNs"] = MeleeFighterKind.NESS,
          ["PlPe"] = MeleeFighterKind.PEACH,
          ["PlPp"] = MeleeFighterKind.POPO,
          ["PlNn"] = MeleeFighterKind.NANA,
          ["PlPk"] = MeleeFighterKind.PIKACHU,
          ["PlSs"] = MeleeFighterKind.SAMUS,
          ["PlYs"] = MeleeFighterKind.YOSHI,
          ["PlPr"] = MeleeFighterKind.PURIN,
          ["PlMt"] = MeleeFighterKind.MEWTWO,
          ["PlLg"] = MeleeFighterKind.LUIGI,
          ["PlMs"] = MeleeFighterKind.MARS,
          ["PlZd"] = MeleeFighterKind.ZELDA,
          ["PlCl"] = MeleeFighterKind.CLINK,
          ["PlDr"] = MeleeFighterKind.DRMARIO,
          ["PlFc"] = MeleeFighterKind.FALCO,
          ["PlPc"] = MeleeFighterKind.PICHU,
          ["PlGw"] = MeleeFighterKind.GAMEWATCH,
          ["PlGn"] = MeleeFighterKind.GANON,
          ["PlFe"] = MeleeFighterKind.EMBLEM,
          ["PlMh"] = MeleeFighterKind.MASTERHAND,
          ["PlCh"] = MeleeFighterKind.CRAZYHAND,
          ["PlBo"] = MeleeFighterKind.BOY,
          ["PlGl"] = MeleeFighterKind.GIRL,
          ["PlGk"] = MeleeFighterKind.GKOOPA,
          ["PlSb"] = MeleeFighterKind.SANDBAG,
      };

  public static MeleeFighterKind? TryFromDatName(string datFileName) {
    if (datFileName.Length < 4) {
      return null;
    }

    return kindByPrefix_.TryGetValue(datFileName[..4], out var kind)
        ? kind
        : null;
  }
}

