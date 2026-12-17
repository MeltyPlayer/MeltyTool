using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

using fin.data.sets;

using readOnly;

namespace fin.data.indexable;

[GenerateReadOnly]
public partial interface IIndexableSet<TIndexable> : IFinSet<TIndexable>
    where TIndexable : IIndexable {
  [Const]
  new bool Contains(int index);
}

public sealed class IndexableSet<TIndexable>(int capacity)
    : IIndexableSet<TIndexable>
    where TIndexable : IIndexable {
  private readonly List<TIndexable> values_ = new(capacity);
  private IndexedBitSet bits_ = new(capacity);

  public IndexableSet() : this(0) { }

  public int Count { get; private set; }

  public void Clear() {
    this.values_.Clear();
    this.bits_.ClearAll();
    this.Count = 0;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool Contains(TIndexable value) => this.Contains(value.Index);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool Contains(int index) => this.bits_.Contains(index);

  public bool Add(TIndexable value) {
    var index = value.Index;
    if (index >= this.values_.Count) {
      CollectionsMarshal.SetCount(this.values_, index + 1);
    }

    this.values_[index] = value;
    if (this.bits_.Set(index)) {
      ++this.Count;
      return true;
    }

    return false;
  }

  public bool Remove(TIndexable value) {
    var index = value.Index;
    if (!this.bits_.Clear(index)) {
      return false;
    }

    --this.Count;
    if (RuntimeHelpers.IsReferenceOrContainsReferences<TIndexable>()) {
      this.values_[index] = default!;
    }
    return true;
  }

  IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();

  public IEnumerator<TIndexable> GetEnumerator() {
    foreach (var i in this.bits_) {
      yield return this.values_[i];
    }
  }
}
