using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

using fin.util.asserts;

namespace fin.data.dictionaries;

/// <summary>
///   A dictionary that accepts null keys.
/// </summary>
public sealed class NullFriendlyDictionary<TKey, TValue>
    : IFinDictionary<TKey, TValue> {
  private readonly object nullLock_ = new();
  private readonly ConcurrentDictionary<TKey, TValue> impl_ = new();

  private bool hasNull_;
  private TValue nullValue_ = default!;

  public int Count {
    get {
      lock (this.nullLock_) {
        return this.impl_.Count + (this.hasNull_ ? 1 : 0);
      }
    }
  }

  public void Clear() {
    lock (this.nullLock_) {
      this.impl_.Clear();
      this.hasNull_ = false;
      this.nullValue_ = default!;
    }
  }

  public IEnumerable<TKey?> Keys {
    get {
      foreach (var key in this.impl_.Keys) {
        yield return key;
      }

      if (this.TryGetNull_(out _)) {
        yield return default;
      }
    }
  }

  public IEnumerable<TValue> Values {
    get {
      foreach (var value in this.impl_.Values) {
        yield return value;
      }

      if (this.TryGetNull_(out var nullValue)) {
        yield return nullValue;
      }
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool ContainsKey(TKey key)
    => key == null ? this.TryGetNull_(out _) : this.impl_.ContainsKey(key);

  public void Add(TKey key, TValue value) {
    if (key == null) {
      lock (this.nullLock_) {
        this.hasNull_ = true;
        this.nullValue_ = value;
      }
    } else {
      this.impl_[key] = value;
    }
  }

  public TValue GetOrAdd(TKey key, Func<TKey, TValue> createHandler) {
    if (key == null) {
      lock (this.nullLock_) {
        if (this.hasNull_) {
          return this.nullValue_;
        }

        var created = createHandler(default!);
        this.nullValue_ = created;
        this.hasNull_ = true;
        return created;
      }
    }

    return this.impl_.GetOrAdd(key, createHandler);
  }

  public bool TryGetValue(TKey key, out TValue value) {
    if (key == null) {
      return this.TryGetNull_(out value);
    }

    return this.impl_.TryGetValue(key, out value!);
  }

  public TValue this[TKey key] {
    get {
      if (!this.TryGetValue(key, out var value)) {
        Asserts.Fail($"Expected to find key {key} in dictionary!");
      }

      return value;
    }
    set => this.Add(key, value);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool Remove(TKey key) => this.Remove(key, out _);

  public bool Remove(TKey key, out TValue value) {
    if (key == null) {
      lock (this.nullLock_) {
        if (!this.hasNull_) {
          value = default!;
          return false;
        }

        value = this.nullValue_;
        this.hasNull_ = false;
        this.nullValue_ = default!;
        return true;
      }
    }

    return this.impl_.TryRemove(key, out value!);
  }

  private bool TryGetNull_(out TValue value) {
    lock (this.nullLock_) {
      if (this.hasNull_) {
        value = this.nullValue_;
        return true;
      }

      value = default!;
      return false;
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public IEnumerator<(TKey, TValue)> GetEnumerator() {
    foreach (var (key, value) in this.impl_) {
      yield return (key, value);
    }

    if (this.TryGetNull_(out var nullValue)) {
      yield return (default!, nullValue);
    }
  }
}