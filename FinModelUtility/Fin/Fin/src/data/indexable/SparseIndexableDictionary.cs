using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

using readOnly;

namespace fin.data.indexable;

[GenerateReadOnly]
public partial interface ISparseIndexableDictionary<in TIndexable, TValue>
    : IEnumerable<TValue>
    where TIndexable : IIndexable {
  new int Count { get; }

  // Have to specify only contains key because "out" method parameters
  // aren't allowed to be covariant:
  // https://github.com/dotnet/csharplang/discussions/5623
  [Const]
  new bool ContainsKey(int index);

  [Const]
  new bool ContainsKey(TIndexable key);

  void Clear();
  new TValue this[int index] { get; set; }
  new TValue this[TIndexable key] { get; set; }

  bool Remove(TIndexable key);
}

public static class SparseIndexableDictionaryExtensions {
  public static bool TryGetValue<TKey, TValue>(
      this IReadOnlySparseIndexableDictionary<TKey, TValue> impl,
      TKey key,
      out TValue value) where TKey : IIndexable
    => impl.TryGetValue(key.Index, out value);

  public static bool TryGetValue<TKey, TValue>(
      this IReadOnlySparseIndexableDictionary<TKey, TValue> impl,
      int index,
      out TValue value) where TKey : IIndexable {
    if (impl.ContainsKey(index)) {
      value = impl[index];
      return true;
    }

    value = default!;
    return false;
  }
}

public sealed class SparseIndexableDictionary<TIndexable, TValue>(int capacity)
    : ISparseIndexableDictionary<TIndexable, TValue>
    where TIndexable : IIndexable {
  private readonly List<TValue> values_ = new(capacity);
  private IndexedBitSet bits_ = new(capacity);

  public SparseIndexableDictionary() : this(0) { }

  public int Count { get; private set; }

  public void Clear() {
    this.values_.Clear();
    this.bits_.ClearAll();
    this.Count = 0;
  }

  public TValue this[int index] {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.values_[index];
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    set {
      if (index >= this.values_.Count) {
        CollectionsMarshal.SetCount(this.values_, index + 1);
      }

      if (this.bits_.Set(index)) {
        ++this.Count;
      }

      this.values_[index] = value;
    }
  }

  public TValue this[TIndexable key] {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this[key.Index];
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    set => this[key.Index] = value;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool ContainsKey(TIndexable key) => this.ContainsKey(key.Index);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool ContainsKey(int index) => this.bits_.Contains(index);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryGetValue(TIndexable? key, out TValue value) {
    if (key != null) {
      return this.TryGetValue(key.Index, out value);
    }

    value = default!;
    return false;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryGetValue(int index, out TValue value) {
    if (this.bits_.Contains(index)) {
      value = this.values_[index];
      return true;
    }

    value = default!;
    return false;
  }

  public bool Remove(TIndexable key) {
    var index = key.Index;
    if (!this.bits_.Clear(index)) {
      return false;
    }

    --this.Count;
    if (RuntimeHelpers.IsReferenceOrContainsReferences<TValue>()) {
      this.values_[index] = default!;
    }
    return true;
  }

  IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();

  public IEnumerator<TValue> GetEnumerator() {
    foreach (var i in this.bits_) {
      yield return this.values_[i];
    }
  }

  public SparseIndexableDictionary<TIndexable, TValue> Clone() {
    var copy = new SparseIndexableDictionary<TIndexable, TValue>(
        this.values_.Capacity);
    copy.values_.AddRange(this.values_);
    copy.bits_ = this.bits_.Clone();
    copy.Count = this.Count;
    return copy;
  }
}
