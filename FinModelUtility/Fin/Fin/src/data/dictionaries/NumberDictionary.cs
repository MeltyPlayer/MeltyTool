using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;

namespace fin.data.dictionaries;

public interface INumberDictionary<TKey, TNumber>
    : IFinCollection<(TKey Key, TNumber Value)>
    where TKey : notnull
    where TNumber : INumber<TNumber> {
  ref TNumber this[TKey key] { get; }
}

public sealed class NumberDictionary<TKey, TNumber>
    : INumberDictionary<TKey, TNumber>
    where TKey : notnull
    where TNumber : INumber<TNumber> {
  private readonly Dictionary<TKey, TNumber> impl_ = new();

  public void Clear() => this.impl_.Clear();

  public int Count => this.impl_.Count;

  public ref TNumber this[TKey key]
    => ref CollectionsMarshal.GetValueRefOrAddDefault(this.impl_, key, out _);

  IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();

  public IEnumerator<(TKey Key, TNumber Value)> GetEnumerator() => this.impl_
      .Select(kvp => (kvp.Key, kvp.Value))
      .GetEnumerator();
}