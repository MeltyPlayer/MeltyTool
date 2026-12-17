using System.Linq;

using fin.data.sets;
using fin.util.asserts;

using NUnit.Framework;

using Assert = Microsoft.VisualStudio.TestTools.UnitTesting.Assert;

namespace fin.data;

public sealed class OrderedHashSetTests {
  [Test]
  public void TestPreservesInsertionOrderWithAddRemoveAndClear() {
    var set = new OrderedHashSet<string>();
    Assert.AreEqual(0, set.Count);

    Assert.IsTrue(set.Add("a"));
    Assert.IsTrue(set.Add("b"));
    Assert.IsFalse(set.Add("a"));
    Assert.IsTrue(set.Add("c"));

    Assert.AreEqual(3, set.Count);
    Asserts.SequenceEqual(["a", "b", "c"], set.ToArray());

    Assert.IsTrue(set.Remove("b"));
    Assert.IsFalse(set.Remove("b"));
    Assert.IsTrue(set.Add("b"));

    Assert.AreEqual(3, set.Count);
    Asserts.SequenceEqual(["a", "c", "b"], set.ToArray());

    set.Clear();
    Assert.AreEqual(0, set.Count);
    Assert.IsFalse(set.Contains("a"));
    Asserts.SequenceEqual([], set.ToArray());
  }
}

