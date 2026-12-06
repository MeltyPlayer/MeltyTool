namespace fin.picross.solver.methods;

/// <summary>
/// Shared exact 1D nonogram line solver using forward-backward dynamic programming.
/// Cell encoding: -1 = unknown, 0 = empty, 1 = filled.
/// </summary>
public static class ExactLineDp {
  public readonly record struct ClueSpec(int Length, int? FixedStartIndex);

  /// <summary>
  /// Solves all deterministic single-line deductions for a line.
  /// Returns false if the current line state admits zero valid clue placements.
  /// </summary>
  public static bool TryPropagateLine(
      Span<int> cells,
      ReadOnlySpan<ClueSpec> clues,
      out bool changed,
      Span<int> uniqueClueStarts = default) {
    changed = false;
    int length = cells.Length;
    int clueCount = clues.Length;

    if (!uniqueClueStarts.IsEmpty) {
      uniqueClueStarts.Fill(-1);
    }

    if (clueCount == 1 && clues[0].Length == 0) {
      for (int i = 0; i < length; ++i) {
        if (cells[i] == 1) {
          return false;
        }
        if (cells[i] == -1) {
          cells[i] = 0;
          changed = true;
        }
      }

      if (!uniqueClueStarts.IsEmpty && clues[0].FixedStartIndex == null) {
        uniqueClueStarts[0] = 0;
      }
      return true;
    }

    Span<int> prefFill = length <= 128 ? stackalloc int[length + 1] : new int[length + 1];
    Span<int> prefEmpty = length <= 128 ? stackalloc int[length + 1] : new int[length + 1];
    prefFill[0] = 0;
    prefEmpty[0] = 0;
    for (int i = 0; i < length; ++i) {
      prefFill[i + 1] = prefFill[i] + (cells[i] == 1 ? 1 : 0);
      prefEmpty[i + 1] = prefEmpty[i] + (cells[i] == 0 ? 1 : 0);
    }

    var fwd = new bool[clueCount + 1, length + 1];
    for (int p = 0; p <= length; ++p) {
      fwd[0, p] = prefFill[p] == 0;
    }

    for (int j = 1; j <= clueCount; ++j) {
      var clue = clues[j - 1];
      int w = clue.Length;
      int? fixedStart = clue.FixedStartIndex;

      for (int p = 1; p <= length; ++p) {
        bool ok = cells[p - 1] != 1 && fwd[j, p - 1];
        if (!ok && p >= w) {
          int s = p - w;
          if ((fixedStart == null || s == fixedStart.Value) &&
              prefEmpty[p] == prefEmpty[s]) {
            ok = j == 1
                ? fwd[0, s]
                : (s >= 1 && cells[s - 1] != 1 && fwd[j - 1, s - 1]);
          }
        }
        fwd[j, p] = ok;
      }
    }

    if (!fwd[clueCount, length]) {
      return false;
    }

    var bwd = new bool[clueCount + 1, length + 1];
    for (int p = 0; p <= length; ++p) {
      bwd[clueCount, p] = prefFill[length] == prefFill[p];
    }

    Span<int> fillDiff = length <= 128 ? stackalloc int[length + 1] : new int[length + 1];
    fillDiff.Clear();

    for (int j = clueCount - 1; j >= 0; --j) {
      var clue = clues[j];
      int w = clue.Length;
      int? fixedStart = clue.FixedStartIndex;
      int validStartCount = 0;
      int onlyStart = -1;

      for (int p = length - 1; p >= 0; --p) {
        bool ok = cells[p] != 1 && bwd[j, p + 1];
        if (p + w <= length &&
            (fixedStart == null || p == fixedStart.Value) &&
            prefEmpty[p + w] == prefEmpty[p]) {
          bool leftOk = j == 0
              ? fwd[0, p]
              : (p >= 1 && cells[p - 1] != 1 && fwd[j, p - 1]);
          bool rightOk = j == clueCount - 1
              ? bwd[clueCount, p + w]
              : (p + w < length && cells[p + w] != 1 && bwd[j + 1, p + w + 1]);

          if (leftOk && rightOk) {
            fillDiff[p]++;
            fillDiff[p + w]--;
            ++validStartCount;
            onlyStart = p;
          }

          if (rightOk) {
            ok = true;
          }
        }
        bwd[j, p] = ok;
      }

      if (!uniqueClueStarts.IsEmpty &&
          fixedStart == null &&
          validStartCount == 1) {
        uniqueClueStarts[j] = onlyStart;
      }
    }

    int coverage = 0;
    for (int x = 0; x < length; ++x) {
      coverage += fillDiff[x];
      if (cells[x] != -1) {
        continue;
      }

      bool canBeFilled = coverage > 0;
      bool canBeEmpty = false;
      for (int j = 0; j <= clueCount; ++j) {
        if (fwd[j, x] && bwd[j, x + 1]) {
          canBeEmpty = true;
          break;
        }
      }

      if (!canBeFilled && !canBeEmpty) {
        return false;
      }

      if (canBeFilled && !canBeEmpty) {
        cells[x] = 1;
        changed = true;
      } else if (!canBeFilled && canBeEmpty) {
        cells[x] = 0;
        changed = true;
      }
    }

    return true;
  }
}

