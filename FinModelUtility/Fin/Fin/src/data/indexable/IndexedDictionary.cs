using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

using readOnly;

namespace fin.data.indexable;

[GenerateReadOnly]
public partial interface IIndexedDictionary<TValue>
    : IEnumerable<(int, TValue)> {
  [Const]
  new bool ContainsKey(int index);

  void Clear();
  new TValue this[int index] { get; set; }

  new IEnumerable<TValue> Values { get; }
}

public static class IndexedDictionaryExtensions {
  public static bool TryGetValue<TValue>(
      this IReadOnlyIndexedDictionary<TValue> impl,
      int index,
      out TValue value) {
    if (impl.ContainsKey(index)) {
      value = impl[index];
      return true;
    }

    value = default!;
    return false;
  }
}

public sealed class IndexedDictionary<TValue>(int capacity)
    : IIndexedDictionary<TValue> {
  private readonly List<TValue> values_ = new(capacity);
  private IndexedBitSet bits_ = new(capacity);

  public IndexedDictionary() : this(0) { }

  public void Clear() {
    this.values_.Clear();
    this.bits_.ClearAll();
  }

  public TValue this[int index] {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.values_[index];
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    set {
      if (index >= this.values_.Count) {
        CollectionsMarshal.SetCount(this.values_, index + 1);
      }

      this.values_[index] = value;
      this.bits_.Set(index);
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool ContainsKey(int index) => this.bits_.Contains(index);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryGetValue(int index, out TValue value) {
    if (this.bits_.Contains(index)) {
      value = this.values_[index];
      return true;
    }

    value = default!;
    return false;
  }

  IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();

  public IEnumerator<(int, TValue)> GetEnumerator() {
    foreach (var i in this.bits_) {
      yield return (i, this.values_[i]);
    }
  }

  public IEnumerable<TValue> Values {
    get {
      foreach (var i in this.bits_) {
        yield return this.values_[i];
      }
    }
  }
}
