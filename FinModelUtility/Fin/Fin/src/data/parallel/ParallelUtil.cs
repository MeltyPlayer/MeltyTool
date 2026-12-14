using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace fin.data.parallel;

public static class ParallelUtil {
  public static Dictionary<TKey, TValue> ToDictionaryParallelized<
      T, TKey, TValue>(
      T[] inputs,
      Func<T, TKey> keySelector,
      Func<T, TValue> valueSelector,
      IEqualityComparer<TKey>? keyComparer = null) where TKey : notnull {
    var dictionary = new Dictionary<TKey, TValue>(inputs.Length, keyComparer);

    Parallel.For(
        0,
        inputs.Length,
        i => {
          var input = inputs[i];

          var key = keySelector(input);
          var value = valueSelector(input);

          lock (dictionary) {
            dictionary[key] = value;
          }
        });

    return dictionary;
  }
}