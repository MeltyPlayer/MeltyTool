using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

using fin.data.indexable;
using fin.util.asserts;

namespace fin.data.lists;

public interface IReadOnlySparseList<T> : IReadOnlyFinList<T> {
  bool Has(int index);
  bool TryGetValue(int index, [MaybeNullWhen(false)] out T value);
  IEnumerable<(int Index, T Value)> GetIndexedValues();
}

public interface ISparseList<T> : IReadOnlySparseList<T>, IFinList<T> {
  new int Count { get; }
  new T this[int index] { get; set; }
  bool Remove(int index);
}

public sealed class SparseList<T>(int capacity = 0) : ISparseList<T> {
  private readonly List<T> impl_ = [with(capacity)];
  private IndexedBitSet bits_ = new(capacity);

  public void Clear() {
    this.impl_.Clear();
    this.bits_.ClearAll();
    this.Count = 0;
  }

  public int Count { get; private set; }

  public T this[int index] {
    get {
      Asserts.True(this.TryGetValue(index, out T? value));
      return value!;
    }
    set {
      if (index >= this.impl_.Count) {
        CollectionsMarshal.SetCount(this.impl_, index + 1);
      }

      this.impl_[index] = value;
      if (this.bits_.Set(index)) {
        this.Count++;
      }
    }
  }

  public bool Remove(int index) {
    if (!this.bits_.Clear(index)) {
      return false;
    }

    --this.Count;
    if (RuntimeHelpers.IsReferenceOrContainsReferences<T>()) {
      this.impl_[index] = default!;
    }

    return true;
  }

  public bool Has(int index) => this.bits_.Contains(index);

  public bool TryGetValue(int index, [MaybeNullWhen(false)] out T value) {
    if (this.bits_.Contains(index)) {
      value = this.impl_[index]!;
      return true;
    }

    value = default;
    return false;
  }

  IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();

  public IEnumerator<T> GetEnumerator() {
    foreach (var i in this.bits_) {
      yield return this.impl_[i];
    }
  }

  public IEnumerable<(int Index, T Value)> GetIndexedValues() {
    foreach (var i in this.bits_) {
      yield return (i, this.impl_[i]);
    }
  }
}