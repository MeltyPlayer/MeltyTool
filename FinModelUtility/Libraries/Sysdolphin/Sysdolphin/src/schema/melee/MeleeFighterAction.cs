using System.Text;

using schema.binary;

namespace sysdolphin.schema.melee;

public enum ModelPartEventType : byte {
  SET,
  ADD,
  RESET_ALL,
  CLEAR_ALL,
}

public readonly record struct ModelPartVisibilityEvent(
    int Frame,
    ModelPartEventType Type,
    int Slot,
    int Entry);

public sealed record MeleeFighterAction(
    string? Name,
    uint SubactionScriptOffset,
    IReadOnlyList<ModelPartVisibilityEvent> VisibilityEvents);

/// <summary>
///   Parses FighterActionTable / DemoActionTable entries and their subaction
///   visibility opcodes from SSBM ftData files, verified against main.dol
///   (subaction dispatcher at 0x800732a8, table at 0x803c06e8, SetModelPart
///   at 0x80071d40 / 0x7C, ResetAll at 0x80071d94 / 0x80, ClearAll at
///   0x80071dcc / 0x84).
/// </summary>
public static class MeleeFighterActionTableReader {
  private const int ACTION_ENTRY_BYTES = 24;
  private const int DEMO_ACTION_MAX_ROWS = 14;
  private const int MAX_SUBACTION_STEPS = 512;

  public static IReadOnlyList<MeleeFighterAction> ReadFighterActions(
      IBinaryReader br,
      uint fighterActionTableOffset,
      uint tableEndOffset) {
    if (fighterActionTableOffset == 0 ||
        tableEndOffset <= fighterActionTableOffset) {
      return [];
    }

    var rowCount =
        (int) ((tableEndOffset - fighterActionTableOffset) / ACTION_ENTRY_BYTES);
    return ReadActionRows_(br, fighterActionTableOffset, rowCount, false);
  }

  public static IReadOnlyList<MeleeFighterAction> ReadDemoActions(
      IBinaryReader br,
      uint demoActionTableOffset) {
    if (demoActionTableOffset == 0) {
      return [];
    }

    return ReadActionRows_(
        br,
        demoActionTableOffset,
        DEMO_ACTION_MAX_ROWS,
        true);
  }

  private static IReadOnlyList<MeleeFighterAction> ReadActionRows_(
      IBinaryReader br,
      uint tableOffset,
      int maxRows,
      bool stopOnInvalidName) {
    var actions = new List<MeleeFighterAction>();
    var brLength = (uint) br.Length;
    if (tableOffset + ACTION_ENTRY_BYTES > brLength) {
      return actions;
    }

    for (var i = 0; i < maxRows; ++i) {
      var entryOffset = tableOffset + (uint) (i * ACTION_ENTRY_BYTES);
      if (entryOffset + ACTION_ENTRY_BYTES > brLength) {
        break;
      }

      uint nameOffset = 0, animOffset = 0, animSize = 0, subactionOffset = 0;
      uint flags = 0;
      br.ScopedReadAt(entryOffset, () => {
        nameOffset = br.ReadUInt32();
        animOffset = br.ReadUInt32();
        animSize = br.ReadUInt32();
        subactionOffset = br.ReadUInt32();
        flags = br.ReadUInt32();
        br.ReadUInt32();
      });

      if (nameOffset >= brLength || subactionOffset >= brLength) {
        break;
      }

      string? name = null;
      if (nameOffset != 0) {
        name = TryReadAsciiString_(br, nameOffset);
        if (stopOnInvalidName &&
            (name == null ||
             (!name.Contains("Share_ACTION_", StringComparison.Ordinal) &&
              !name.EndsWith("_figatree", StringComparison.Ordinal)))) {
          break;
        }
      }

      if (subactionOffset == 0 || name == null) {
        continue;
      }

      var visibilityEvents =
          ParseSubactionVisibilityEvents(br, subactionOffset);
      if (visibilityEvents.Count > 0) {
        actions.Add(
            new MeleeFighterAction(name, subactionOffset, visibilityEvents));
      }
    }

    return actions;
  }

  public static IReadOnlyList<ModelPartVisibilityEvent>
      ParseSubactionVisibilityEvents(IBinaryReader br, uint entryOffset) {
    var events = new List<ModelPartVisibilityEvent>();
    var brLength = (uint) br.Length;
    var callStack = new Stack<uint>();
    var loopStack = new Stack<(uint bodyOffset, int remaining)>();
    var visitedHeads = new HashSet<uint> { entryOffset };

    var pos = entryOffset;
    var currentFrame = 0;
    var steps = 0;

    while (pos + 4 <= brLength && steps++ < MAX_SUBACTION_STEPS) {
      uint word = 0;
      br.ScopedReadAt(pos, () => word = br.ReadUInt32());

      var opcode = word >> 26;
      if (opcode == 0) { // End of script (0x00)
        if (callStack.TryPop(out var returnPos)) {
          pos = returnPos;
          continue;
        }
        break;
      }

      switch (opcode) {
        case 1: // SyncTimer (0x04)
          currentFrame += (int) (word & 0x3FFFFFF);
          pos += 4;
          break;
        case 2: // AsyncTimer (0x08)
          currentFrame = (int) (word & 0x3FFFFFF);
          pos += 4;
          break;
        case 3: // SetLoop (0x0C)
          loopStack.Push((pos + 4, (int) (word & 0x3FFFFFF)));
          pos += 4;
          break;
        case 4: // ExecLoop (0x10)
          if (loopStack.Count > 0) {
            var (bodyOffset, remaining) = loopStack.Pop();
            if (remaining > 1) {
              loopStack.Push((bodyOffset, remaining - 1));
              pos = bodyOffset;
              break;
            }
          }
          pos += 4;
          break;
        case 5: { // Subroutine (0x14)
          if (pos + 8 > brLength) {
            return events;
          }
          uint target = 0;
          br.ScopedReadAt(pos + 4, () => target = br.ReadUInt32());
          if (target != 0 && target + 4 <= brLength && visitedHeads.Add(target)) {
            callStack.Push(pos + 8);
            pos = target;
          } else {
            pos += 8;
          }
          break;
        }
        case 6: // Return (0x18)
          if (callStack.TryPop(out var retPos)) {
            pos = retPos;
          } else {
            return events;
          }
          break;
        case 7: { // Goto (0x1C)
          if (pos + 8 > brLength) {
            return events;
          }
          uint target = 0;
          br.ScopedReadAt(pos + 4, () => target = br.ReadUInt32());
          if (target != 0 && target + 4 <= brLength && visitedHeads.Add(target)) {
            pos = target;
          } else {
            return events;
          }
          break;
        }
        case 31: { // SetModelPart (0x7C..0x7F)
          var slot = ((int) (word << 6)) >> 25;
          var entry = ((int) (word << 13)) >> 13;
          events.Add(new ModelPartVisibilityEvent(
                         currentFrame,
                         ModelPartEventType.SET,
                         slot,
                         entry));
          pos += 4;
          break;
        }
        case 32: // ResetAllModelParts (0x80..0x83)
          events.Add(new ModelPartVisibilityEvent(
                         currentFrame,
                         ModelPartEventType.RESET_ALL,
                         0,
                         0));
          pos += 4;
          break;
        case 33: // ClearAllModelParts (0x84..0x87)
          events.Add(new ModelPartVisibilityEvent(
                         currentFrame,
                         ModelPartEventType.CLEAR_ALL,
                         0,
                         0));
          pos += 4;
          break;
        default:
          pos += 4u * GetCommandWordCount_(opcode);
          break;
      }
    }

    return events;
  }

  private static uint GetCommandWordCount_(uint opcode) => opcode switch {
      5 or 7   => 2, // Subroutine, Goto
      10 or 11 => 5, // SpawnGraphic (0x28), Hitbox (0x2C)
      17       => 3, // SoundEffect (0x44)
      34       => 3, // Article/State? (0x88)
      54 or 55 => 3, // Character SFX (0xD8, 0xDC)
      56       => 2, // Unk (0xE0)
      _        => 1,
  };

  private static string? TryReadAsciiString_(IBinaryReader br, uint offset) {
    string? result = null;
    br.ScopedReadAt(offset, () => {
      var sb = new StringBuilder();
      while (br.Position < br.Length && sb.Length < 128) {
        var b = br.ReadByte();
        if (b == 0) {
          result = sb.ToString();
          return;
        }
        if (b is < 0x20 or > 0x7E) {
          return;
        }
        sb.Append((char) b);
      }
    });
    return result;
  }
}
