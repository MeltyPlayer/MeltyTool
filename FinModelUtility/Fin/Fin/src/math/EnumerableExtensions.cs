using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace fin.math;

public static class EnumerableExtensions {
  public static Vector2 Average<T>(
      this IEnumerable<T> values,
      Func<T, Vector2> converter)
    => values.Select(converter).Average();

  public static Vector2 Average<T>(
      this IEnumerable<T> values,
      Func<T, int, Vector2> converter)
    => values.Select(converter).Average();

  public static Vector2 Average(this IEnumerable<Vector2> values) {
    var total = Vector2.Zero;
    foreach (var value in values) {
      total += value;
    }

    return total;
  }


  public static Vector3 Average<T>(
      this IEnumerable<T> values,
      Func<T, Vector3> converter)
    => values.Select(converter).Average();

  public static Vector3 Average<T>(
      this IEnumerable<T> values,
      Func<T, int, Vector3> converter)
    => values.Select(converter).Average();

  public static Vector3 Average(this IEnumerable<Vector3> values) {
    var total = Vector3.Zero;
    foreach (var value in values) {
      total += value;
    }

    return total;
  }


  public static Vector4 Average<T>(
      this IEnumerable<T> values,
      Func<T, Vector4> converter)
    => values.Select(converter).Average();

  public static Vector4 Average<T>(
      this IEnumerable<T> values,
      Func<T, int, Vector4> converter)
    => values.Select(converter).Average();

  public static Vector4 Average(this IEnumerable<Vector4> values) {
    var total = Vector4.Zero;
    foreach (var value in values) {
      total += value;
    }

    return total;
  }
}