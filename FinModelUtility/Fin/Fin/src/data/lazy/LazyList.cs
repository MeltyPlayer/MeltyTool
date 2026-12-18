using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

using fin.data.indexable;

namespace fin.data.lazy;

/// <summary>
///   List implementation that lazily populates its entries when accessed.
/// </summary>
public sealed class LazyList<T> : ILazyArray<T> {
  private readonly List<T> impl_ = [];
  private IndexedBitSet populated_ = new();
  private readonly Func<int, T> handler_;

  public LazyList(Func<int, T> handler) {
    this.handler_ = handler;
  }

  public LazyList(Func<LazyList<T>, int, T> handler) {
    this.handler_ = (int key) => handler(this, key);
  }

  public int Count => this.impl_.Count;

  public void Clear() {
    this.impl_.Clear();
    this.populated_.ClearAll();
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool ContainsKey(int key)
    => (uint) key < (uint) this.impl_.Count && this.populated_.Contains(key);

  public T GetOrAdd(int key, Func<int, T> createHandler) {
    if (this.ContainsKey(key)) {
      return this.impl_[key];
    }

    if (key >= this.impl_.Count) {
      CollectionsMarshal.SetCount(this.impl_, key + 1);
    }

    this.populated_.Set(key);
    return this.impl_[key] = createHandler(key);
  }

  public bool Remove(int key) => this.Remove(key, out _);

  public bool Remove(int key, out T value) {
    if (this.ContainsKey(key)) {
      value = this.impl_[key];
      this.populated_.Clear(key);
      if (RuntimeHelpers.IsReferenceOrContainsReferences<T>()) {
        this.impl_[key] = default!;
      }
      return true;
    }

    value = default!;
    return false;
  }

  public T this[int key] {
    get {
      if (this.ContainsKey(key)) {
        return this.impl_[key];
      }

      if (key >= this.impl_.Count) {
        CollectionsMarshal.SetCount(this.impl_, key + 1);
      }

      this.populated_.Set(key);
      return this.impl_[key] = this.handler_(key);
    }
    set {
      if (key >= this.impl_.Count) {
        CollectionsMarshal.SetCount(this.impl_, key + 1);
      }

      this.populated_.Set(key);
      this.impl_[key] = value;
    }
  }

  public IEnumerable<int> Keys {
    get {
      foreach (var i in this.populated_) {
        yield return i;
      }
    }
  }

  public IEnumerable<T> Values {
    get {
      foreach (var i in this.populated_) {
        yield return this.impl_[i];
      }
    }
  }

  IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();

  public IEnumerator<(int Key, T Value)> GetEnumerator() {
    foreach (var i in this.populated_) {
      yield return (i, this.impl_[i]);
    }
  }
}
