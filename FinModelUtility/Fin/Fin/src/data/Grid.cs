using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

using fin.util.asserts;

using readOnly;

namespace fin.data;

[GenerateReadOnly]
public partial interface IGrid<T> {
  new int Width { get; }
  new int Height { get; }
  new T this[int x, int y] { get; set; }
}

public sealed class Grid<T> : IGrid<T> {
  private readonly T[] impl_;

  public Grid(int width, int height, T defaultValue = default!) {
    this.Width = width;
    this.Height = height;

    this.impl_ = new T[width * height];
    if (!EqualityComparer<T>.Default.Equals(defaultValue, default!)) {
      Array.Fill(this.impl_, defaultValue);
    }
  }

  public Grid(int width, int height, Func<T> defaultValueHandler) {
    this.Width = width;
    this.Height = height;

    this.impl_ = new T[width * height];
    for (var i = 0; i < this.impl_.Length; ++i) {
      this.impl_[i] = defaultValueHandler();
    }
  }

  public delegate T DefaultValueHandler(int x, int y);

  public Grid(int width, int height, DefaultValueHandler defaultValueHandler) {
    this.Width = width;
    this.Height = height;

    this.impl_ = new T[width * height];
    var i = 0;
    for (var y = 0; y < height; ++y) {
      for (var x = 0; x < width; ++x) {
        this.impl_[i++] = defaultValueHandler(x, y);
      }
    }
  }

  internal void Fill(T value) => Array.Fill(this.impl_, value);

  public int Width { get; }
  public int Height { get; }

  public T this[int x, int y] {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.impl_[this.GetIndex_(x, y)];
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    set => this.impl_[this.GetIndex_(x, y)] = value;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private int GetIndex_(int x, int y) {
    if (!(x >= 0 && x < this.Width && y >= 0 && y < this.Height)) {
      Asserts.Fail(
          $"Expected ({x}, {y}) to be a valid index in grid of size ({this.Width}, {this.Height}).");
    }

    return y * this.Width + x;
  }
}

public static class GridExtensions {
  public static void Fill<T>(this IGrid<T> grid, T value) {
    if (grid is Grid<T> concreteGrid) {
      concreteGrid.Fill(value);
      return;
    }

    for (var y = 0; y < grid.Height; ++y) {
      for (var x = 0; x < grid.Width; ++x) {
        grid[x, y] = value;
      }
    }
  }

  public static IEnumerable<T> GetColumn<T>(this IReadOnlyGrid<T> grid, int x) {
    for (var y = 0; y < grid.Height; ++y) {
      yield return grid[x, y];
    }
  }

  public static void GetColumn<T>(this IReadOnlyGrid<T> grid,
                                  int x,
                                  Span<T> dst) {
    for (var y = 0; y < grid.Height; ++y) {
      dst[y] = grid[x, y];
    }
  }

  public static IEnumerable<T> GetRow<T>(this IReadOnlyGrid<T> grid, int y) {
    for (var x = 0; x < grid.Width; ++x) {
      yield return grid[x, y];
    }
  }

  public static void GetRow<T>(this IReadOnlyGrid<T> grid,
                               int y,
                               Span<T> dst) {
    for (var x = 0; x < grid.Width; ++x) {
      dst[x] = grid[x, y];
    }
  }
}