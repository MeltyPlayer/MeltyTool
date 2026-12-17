using System.Collections;
using System.Linq;

using fin.data.indexable;
using fin.util.asserts;

using NUnit.Framework;

using Assert = Microsoft.VisualStudio.TestTools.UnitTesting.Assert;

namespace fin.data;

public sealed class SparseIndexableDictionaryTests {
  private class IndexableImpl(int index) : IIndexable {
    public int Index { get; } = index;
  }

  [Test]
  public void TestEnumeratorClear() {
    var dict = new SparseIndexableDictionary<IndexableImpl, string>();

    var index1 = new IndexableImpl(1);

    Assert.AreEqual(false, dict.TryGetValue(index1, out _));

    dict[index1] = "string1";

    Assert.AreEqual(true, dict.TryGetValue(index1, out _));

    dict.Clear();

    Assert.AreEqual(false, dict.TryGetValue(index1, out _));
  }

  [Test]
  public void TestEnumeratorGet() {
    var dict = new SparseIndexableDictionary<IndexableImpl, string>();

    var index1 = new IndexableImpl(1);
    var index3 = new IndexableImpl(3);
    var index5 = new IndexableImpl(5);

    dict[index3] = "string3";
    dict[index5] = "string5";
    dict[index1] = "string1";

    Assert.AreEqual("string1", dict[index1]);
    Assert.AreEqual("string3", dict[index3]);
    Assert.AreEqual("string5", dict[index5]);
  }

  [Test]
  public void TestEnumeratorTryGet() {
    var dict = new SparseIndexableDictionary<IndexableImpl, string>();

    var index1 = new IndexableImpl(1);
    var index3 = new IndexableImpl(3);
    var index5 = new IndexableImpl(5);

    Assert.AreEqual(false, dict.TryGetValue(index1, out _));
    Assert.AreEqual(false, dict.TryGetValue(index3, out _));
    Assert.AreEqual(false, dict.TryGetValue(index5, out _));

    dict[index3] = "string3";
    dict[index5] = "string5";
    dict[index1] = "string1";

    Assert.AreEqual(true, dict.TryGetValue(index1, out var value1));
    Assert.AreEqual("string1", value1);

    Assert.AreEqual(true, dict.TryGetValue(index3, out var value3));
    Assert.AreEqual("string3", value3);

    Assert.AreEqual(true, dict.TryGetValue(index5, out var value5));
    Assert.AreEqual("string5", value5);
  }

  [Test]
  public void TestEnumeratorLinq() {
    var dict = new SparseIndexableDictionary<IndexableImpl, string>();

    var index1 = new IndexableImpl(1);
    var index3 = new IndexableImpl(3);
    var index5 = new IndexableImpl(5);

    dict[index3] = "string3";
    dict[index5] = "string5";
    dict[index1] = "string1";

    var values = dict.ToArray();
    Asserts.SequenceEqual(
        ["string1", "string3", "string5"],
        values);
  }

  [Test]
  public void TestEnumeratorManually() {
    var dict = new SparseIndexableDictionary<IndexableImpl, string>();

    var index1 = new IndexableImpl(1);
    var index3 = new IndexableImpl(3);
    var index5 = new IndexableImpl(5);

    dict[index3] = "string3";
    dict[index5] = "string5";
    dict[index1] = "string1";

    var enumerator = ((IEnumerable) dict).GetEnumerator();

    Assert.AreEqual(true, enumerator.MoveNext());
    Assert.AreEqual("string1", enumerator.Current);

    Assert.AreEqual(true, enumerator.MoveNext());
    Assert.AreEqual("string3", enumerator.Current);

    Assert.AreEqual(true, enumerator.MoveNext());
    Assert.AreEqual("string5", enumerator.Current);

    Assert.AreEqual(false, enumerator.MoveNext());
  }

  [Test]
  public void TestCountClearRemoveAndMultiWordIndices() {
    var dict = new SparseIndexableDictionary<IndexableImpl, string>();

    var i0 = new IndexableImpl(0);
    var i63 = new IndexableImpl(63);
    var i64 = new IndexableImpl(64);
    var i130 = new IndexableImpl(130);

    dict[i130] = "v130";
    dict[i0] = "v0";
    dict[i64] = "v64";
    dict[i63] = "v63";
    dict[i64] = "v64_updated";

    Assert.AreEqual(4, dict.Count);
    Asserts.SequenceEqual(["v0", "v63", "v64_updated", "v130"], dict.ToArray());

    Assert.AreEqual(true, dict.Remove(i63));
    Assert.AreEqual(false, dict.Remove(i63));
    Assert.AreEqual(3, dict.Count);
    Assert.AreEqual(false, dict.TryGetValue(i63, out _));
    Asserts.SequenceEqual(["v0", "v64_updated", "v130"], dict.ToArray());

    dict.Clear();
    Assert.AreEqual(0, dict.Count);
    Assert.AreEqual(false, dict.TryGetValue(i0, out _));
    Asserts.SequenceEqual([], dict.ToArray());
  }

  [Test]
  public void TestIndexableSetMultiWord() {
    var set = new IndexableSet<IndexableImpl>();
    var i2 = new IndexableImpl(2);
    var i70 = new IndexableImpl(70);

    Assert.AreEqual(true, set.Add(i70));
    Assert.AreEqual(true, set.Add(i2));
    Assert.AreEqual(false, set.Add(i2));
    Assert.AreEqual(2, set.Count);

    Assert.AreEqual(true, set.Contains(i2));
    Assert.AreEqual(true, set.Contains(i70));
    Asserts.SequenceEqual([i2, i70], set.ToArray());

    Assert.AreEqual(true, set.Remove(i2));
    Assert.AreEqual(false, set.Remove(i2));
    Assert.AreEqual(1, set.Count);
    Asserts.SequenceEqual([i70], set.ToArray());

    set.Clear();
    Assert.AreEqual(0, set.Count);
    Assert.AreEqual(false, set.Contains(i70));
  }
}