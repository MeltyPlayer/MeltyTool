using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace fin.data.sets;

public sealed class OrderedHashSet<T> : IFinSet<T> where T : notnull {
  private readonly OrderedDictionary<T, byte> impl_ = [];

  public int Count => this.impl_.Count;

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool Contains(T value) => this.impl_.ContainsKey(value);

  public void Clear() => this.impl_.Clear();

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool Add(T value) => this.impl_.TryAdd(value, 0);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool Remove(T value) => this.impl_.Remove(value);

  IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();

  public IEnumerator<T> GetEnumerator() => this.impl_.Keys.GetEnumerator();
}