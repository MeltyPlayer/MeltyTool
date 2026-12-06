using fin.picross.moves;

namespace fin.picross.solver.methods;

/// <summary>
/// Deterministic proof-by-contradiction solver: tests whether assuming an unknown cell
/// is empty or filled leads to a deterministic 1D line contradiction; if so, the
/// opposite value is provably required without guessing or backtracking.
/// </summary>
public static class PicrossContradictionSolver {
  public static IEnumerable<PicrossCellMove> TryToFindMoves(
      IPicrossBoardState boardState) {
    int width = boardState.Width;
    int height = boardState.Height;

    var baseBoard = new int[width, height];
    for (int y = 0; y < height; ++y) {
      for (int x = 0; x < width; ++x) {
        baseBoard[x, y] = boardState[x, y].Status switch {
            PicrossCellStatus.KNOWN_EMPTY => 0,
            PicrossCellStatus.KNOWN_FILLED => 1,
            _ => -1,
        };
      }
    }

    var colClues = boardState.ColumnLineStates
                             .Select(ToClueSpecs_)
                             .ToArray();
    var rowClues = boardState.RowLineStates
                             .Select(ToClueSpecs_)
                             .ToArray();

    for (int y = 0; y < height; ++y) {
      for (int x = 0; x < width; ++x) {
        if (baseBoard[x, y] != -1) {
          continue;
        }

        if (!IsConsistentAfterSetting_(
                width, height, baseBoard, colClues, rowClues, x, y, 0)) {
          yield return new PicrossCellMove(
              PicrossCellMoveType.MARK_FILLED,
              PicrossCellMoveSource.CONTRADICTION_PROOF,
              x,
              y);
          yield break;
        }

        if (!IsConsistentAfterSetting_(
                width, height, baseBoard, colClues, rowClues, x, y, 1)) {
          yield return new PicrossCellMove(
              PicrossCellMoveType.MARK_EMPTY,
              PicrossCellMoveSource.CONTRADICTION_PROOF,
              x,
              y);
          yield break;
        }
      }
    }
  }

  private static ExactLineDp.ClueSpec[] ToClueSpecs_(IPicrossLineState lineState) {
    var clues = lineState.ClueStates;
    var specs = new ExactLineDp.ClueSpec[clues.Count];
    for (int i = 0; i < clues.Count; ++i) {
      specs[i] = new ExactLineDp.ClueSpec(clues[i].Length, clues[i].StartIndex);
    }
    return specs;
  }

  private static bool IsConsistentAfterSetting_(
      int width,
      int height,
      int[,] baseBoard,
      ExactLineDp.ClueSpec[][] colClues,
      ExactLineDp.ClueSpec[][] rowClues,
      int testX,
      int testY,
      int testValue) {
    var board = (int[,]) baseBoard.Clone();
    board[testX, testY] = testValue;

    var dirtyCols = new bool[width];
    var dirtyRows = new bool[height];
    dirtyCols[testX] = true;
    dirtyRows[testY] = true;

    Span<int> colBuf = height <= 128 ? stackalloc int[height] : new int[height];
    Span<int> rowBuf = width <= 128 ? stackalloc int[width] : new int[width];

    bool anyDirty = true;
    while (anyDirty) {
      anyDirty = false;

      for (int x = 0; x < width; ++x) {
        if (!dirtyCols[x]) {
          continue;
        }
        dirtyCols[x] = false;

        for (int y = 0; y < height; ++y) {
          colBuf[y] = board[x, y];
        }

        if (!ExactLineDp.TryPropagateLine(colBuf, colClues[x], out bool changed)) {
          return false;
        }

        if (changed) {
          for (int y = 0; y < height; ++y) {
            if (board[x, y] != colBuf[y]) {
              board[x, y] = colBuf[y];
              dirtyRows[y] = true;
              anyDirty = true;
            }
          }
        }
      }

      for (int y = 0; y < height; ++y) {
        if (!dirtyRows[y]) {
          continue;
        }
        dirtyRows[y] = false;

        for (int x = 0; x < width; ++x) {
          rowBuf[x] = board[x, y];
        }

        if (!ExactLineDp.TryPropagateLine(rowBuf, rowClues[y], out bool changed)) {
          return false;
        }

        if (changed) {
          for (int x = 0; x < width; ++x) {
            if (board[x, y] != rowBuf[x]) {
              board[x, y] = rowBuf[x];
              dirtyCols[x] = true;
              anyDirty = true;
            }
          }
        }
      }
    }

    return true;
  }
}

