using System.Collections.Generic;
using System.Linq;

using fin.util.enumerables;

namespace fin.data.indexable;

public interface IIndexedDescendantsSet {
  void AddChild(int parent, int child);
  bool TryGetDescendants(int parent, out HashSet<int> descendants);
}

public sealed class IndexedDescendantsSet : IIndexedDescendantsSet {
  private readonly IndexedDictionary<int> parents_ = new();
  private readonly IndexedSetDictionary<int> descendants_ = new();

  public void AddChild(int parent, int child) {
    this.parents_[child] = parent;
    var hasChildChildren = this.TryGetDescendants(child, out var childChildren);

    do {
      var dst = this.descendants_.GetOrCreateSet(parent);
      dst.Add(child);
      if (hasChildChildren) {
        dst.UnionWith(childChildren);
      }
    } while (this.parents_.TryGetValue(parent, out parent));
  }

  public bool TryGetDescendants(int parent, out HashSet<int> descendants)
    => this.descendants_.TryGetSet(parent, out descendants);
}