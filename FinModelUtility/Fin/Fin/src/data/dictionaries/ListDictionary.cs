using System.Collections.Generic;
using System.Linq;

using readOnly;

namespace fin.data.dictionaries;

[GenerateReadOnly]
public partial interface IListDictionary<TKey, TValue> {
  int TotalCount { get; }

  [Const]
  new bool HasList(TKey key);

  new List<TValue> this[TKey key] { get; }

  void ClearList(TKey key);
  void Add(TKey key, TValue value);
  void AddRange(TKey key, IEnumerable<TValue> value);

  new IEnumerable<TKey> Keys { get; }
  new IEnumerable<TValue> Values { get; }
}

public static class ListDictionary {
  public static ListDictionary<TKey, TValue> From<TKey, TValue>(
      TKey key,
      IReadOnlyList<TValue> values) {
    var impl = new ListDictionary<TKey, TValue>();
    impl.AddRange(key, values);
    return impl;
  }

  public static ListDictionary<TKey, TValue> From<TKey, TValue>(
      (TKey key, IReadOnlyList<TValue> values)? nullableTuple) {
    var impl = new ListDictionary<TKey, TValue>();
    if (nullableTuple != null) {
      var tuple = nullableTuple.Value;
      impl.AddRange(tuple.key, tuple.values);
    }

    return impl;
  }
}

/// <summary>
///   An implementation for a dictionary of lists. Each value added for a key
///   will be stored in that key's corresponding list.
/// </summary>
public sealed class ListDictionary<TKey, TValue>(
    IFinDictionary<TKey, List<TValue>> impl)
    : IListDictionary<TKey, TValue> {
  public ListDictionary() : this(
      new NullFriendlyDictionary<TKey, List<TValue>>()) { }

  public int TotalCount {
    get {
      var total = 0;
      foreach (var list in impl.Values) {
        total += list.Count;
      }

      return total;
    }
  }

  public void Clear() => impl.Clear();
  public void ClearList(TKey key) => impl.Remove(key);

  public bool HasList(TKey key) => impl.ContainsKey(key);

  public void Add(TKey key, TValue value)
    => impl.GetOrAdd(key, static _ => []).Add(value);

  public void AddRange(TKey key, IEnumerable<TValue> values)
    => impl.GetOrAdd(key, static _ => []).AddRange(values);

  public List<TValue> this[TKey key] => impl[key];

  public IEnumerable<TKey> Keys => impl.Keys;

  public IEnumerable<TValue> Values {
    get {
      foreach (var list in impl.Values) {
        foreach (var value in list) {
          yield return value;
        }
      }
    }
  }
}