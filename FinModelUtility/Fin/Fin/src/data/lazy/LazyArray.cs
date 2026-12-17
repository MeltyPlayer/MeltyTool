using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

using fin.data.indexable;

namespace fin.data.lazy;

/// <summary>
///   Array implementation that lazily populates its entries when accessed.
/// </summary>
public sealed class LazyArray<T> : ILazyArray<T> {
  private readonly T[] impl_;
  private IndexedBitSet populated_;
  private readonly Func<int, T> handler_;

  private readonly object lock_ = new();

  public LazyArray(int count, Func<int, T> handler) {
    this.impl_ = new T[count];
    this.populated_ = new IndexedBitSet(count);
    this.handler_ = handler;
  }

  public LazyArray(int count, Func<LazyArray<T>, int, T> handler) {
    this.impl_ = new T[count];
    this.populated_ = new IndexedBitSet(count);
    this.handler_ = (int key) => handler(this, key);
  }

  public int Count => this.impl_.Length;

  public void Clear() {
    lock (this.lock_) {
      this.populated_.ClearAll();
      if (RuntimeHelpers.IsReferenceOrContainsReferences<T>()) {
        Array.Clear(this.impl_);
      }
    }
  }

  public T GetOrAdd(int key, Func<int, T> createHandler) {
    lock (this.lock_) {
      if (this.ContainsKey(key)) {
        return this.impl_[key];
      }

      this.populated_.Set(key);
      return this.impl_[key] = createHandler(key);
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool ContainsKey(int key)
    => (uint) key < (uint) this.impl_.Length && this.populated_.Contains(key);

  public bool Remove(int key) => this.Remove(key, out _);

  public bool Remove(int key, out T value) {
    lock (this.lock_) {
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
  }

  public T this[int key] {
    get {
      lock (this.lock_) {
        if (this.ContainsKey(key)) {
          return this.impl_[key];
        }

        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint) key, (uint) this.impl_.Length, nameof(key));
        this.populated_.Set(key);
        return this.impl_[key] = this.handler_(key);
      }
    }
    set {
      lock (this.lock_) {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint) key, (uint) this.impl_.Length, nameof(key));
        this.populated_.Set(key);
        this.impl_[key] = value;
      }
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
