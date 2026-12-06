using fin.picross.moves;

namespace fin.picross.solver.methods;

/// <summary>
/// Deterministically deduces all forced filled cells, empty cells, and uniquely
/// positioned clues on a single line via exact forward-backward dynamic programming.
/// </summary>
public sealed class ExactLineSolverMethod : IPicrossSolverMethod {
  public IEnumerable<IPicrossMove1d> TryToFindMoves(
      IPicrossBoardState _,
      IPicrossLineState lineState) {
    if (lineState.IsSolved) {
      yield break;
    }

    var cellStates = lineState.CellStates;
    var clueStates = lineState.ClueStates;
    int length = cellStates.Count;
    int clueCount = clueStates.Count;

    var cells = new int[length];
    for (int i = 0; i < length; ++i) {
      cells[i] = cellStates[i].Status switch {
          PicrossCellStatus.KNOWN_EMPTY => 0,
          PicrossCellStatus.KNOWN_FILLED => 1,
          _ => -1,
      };
    }

    var clues = new ExactLineDp.ClueSpec[clueCount];
    for (int j = 0; j < clueCount; ++j) {
      var clueState = clueStates[j];
      clues[j] = new ExactLineDp.ClueSpec(clueState.Length, clueState.StartIndex);
    }

    var uniqueClueStarts = new int[clueCount];
    if (!ExactLineDp.TryPropagateLine(cells, clues, out bool changed, uniqueClueStarts)) {
      yield break;
    }

    for (int j = 0; j < clueCount; ++j) {
      if (!clueStates[j].Solved && uniqueClueStarts[j] != -1) {
        yield return new PicrossClueMove(
            PicrossClueMoveSource.EXACT_LINE_SOLVER,
            clueStates[j].Clue,
            uniqueClueStarts[j]);
      }
    }

    if (!changed) {
      yield break;
    }

    for (int i = 0; i < length; ++i) {
      if (cellStates[i].Status == PicrossCellStatus.UNKNOWN && cells[i] != -1) {
        yield return new PicrossCellMove1d(
            cells[i] == 1
                ? PicrossCellMoveType.MARK_FILLED
                : PicrossCellMoveType.MARK_EMPTY,
            PicrossCellMoveSource.EXACT_LINE_SOLVER,
            i);
      }
    }
  }
}

