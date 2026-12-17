using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace fin.data.counters;

public sealed class CounterSet<T> : IEnumerable<KeyValuePair<T, int>> where T : notnull {
  private readonly Dictionary<T, int> impl_ = new();

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public int GetCount(T key) => this.impl_.GetValueOrDefault(key, 0);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public int Increment(T key) {
    ref var count = ref CollectionsMarshal.GetValueRefOrAddDefault(
        this.impl_, key, out _);
    return ++count;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public int Decrement(T key) {
    ref var count = ref CollectionsMarshal.GetValueRefOrAddDefault(
        this.impl_, key, out _);
    return --count;
  }

  public void Clear() => this.impl_.Clear();
  public int Count => this.impl_.Count;

  IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();

  public IEnumerator<KeyValuePair<T, int>> GetEnumerator()
    => this.impl_.GetEnumerator();
}