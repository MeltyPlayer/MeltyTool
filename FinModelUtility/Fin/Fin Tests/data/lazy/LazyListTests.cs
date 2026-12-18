using fin.util.asserts;

using NUnit.Framework;

using Assert = Microsoft.VisualStudio.TestTools.UnitTesting.Assert;

namespace fin.data.lazy;

public sealed class LazyListTests {
  [Test]
  public void TestWithKeyAndValueHandler() {
    var invokeCount = 0;
    var lazyList = new LazyList<string>(i => {
      invokeCount++;
      return $"foo{i}";
    });

    Assert.AreEqual(0, lazyList.Count);
    Assert.AreEqual(0, invokeCount);
    Assert.IsFalse(lazyList.ContainsKey(1));

    Assert.AreEqual("foo1", lazyList[1]);
    Assert.AreEqual(2, lazyList.Count);
    Assert.AreEqual(1, invokeCount);
    Assert.IsTrue(lazyList.ContainsKey(1));
    Assert.IsFalse(lazyList.ContainsKey(0));

    // Reuses existing value
    Assert.AreEqual("foo1", lazyList[1]);
    Assert.AreEqual(2, lazyList.Count);
    Assert.AreEqual(1, invokeCount);
  }

  [Test]
  public void TestEnumeratorsAndClear() {
    var lazyList = new LazyList<string>(i => $"foo{i}");

    Assert.AreEqual("foo3", lazyList[3]);
    Assert.AreEqual("foo1", lazyList[1]);
    Assert.AreEqual("foo5", lazyList[5]);

    Asserts.SequenceEqual(lazyList.Keys, [1, 3, 5]);
    Asserts.SequenceEqual(lazyList.Values, ["foo1", "foo3", "foo5"]);

    lazyList.Remove(3);
    Asserts.SequenceEqual(lazyList.Keys, [1, 5]);

    lazyList.Clear();
    Assert.AreEqual(0, lazyList.Count);
    Asserts.SequenceEqual(lazyList.Keys, []);
  }

  [Test]
  public void TestAssertsEqualBothNull() {
    string? lhs = null;
    string? rhs = null;
    Assert.IsTrue(Asserts.Equal(lhs, rhs));
    Assert.IsTrue(Asserts.Equal((object?) lhs, (object?) rhs));
  }
}
