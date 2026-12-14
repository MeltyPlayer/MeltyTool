using System;
using System.Threading.Tasks;

using fin.data.dictionaries;

using NUnit.Framework;

using Assert = Microsoft.VisualStudio.TestTools.UnitTesting.Assert;

namespace fin.data;

public sealed class NullFriendlyDictionaryTests {
  [Test]
  public void TestAdd() {
    var impl = new NullFriendlyDictionary<string?, string>();
    impl.Add("foo", "bar");
    impl.Add(null, "goo");

    Assert.AreEqual(2, impl.Count);
    Assert.AreEqual("bar", impl["foo"]);
    Assert.AreEqual("goo", impl[null]);
  }

  [Test]
  public void TestClear() {
    var impl = new NullFriendlyDictionary<string?, string>();
    impl.Add("foo", "bar");
    impl.Add(null, "goo");

    impl.Clear();

    Assert.AreEqual(0, impl.Count);
    Assert.IsFalse(impl.ContainsKey("foo"));
    Assert.IsFalse(impl.ContainsKey(null));
    Assert.IsFalse(impl.TryGetValue(null, out var nullValue));
    Assert.IsNull(nullValue);
  }

  [Test]
  public void TestRemoveClearsNullValue() {
    var impl = new NullFriendlyDictionary<string?, string>();
    impl.Add("foo", "bar");
    impl.Add(null, "goo");

    Assert.IsTrue(impl.Remove(null, out var removed));
    Assert.AreEqual("goo", removed);
    Assert.AreEqual(1, impl.Count);
    Assert.IsFalse(impl.ContainsKey(null));

    Assert.IsFalse(impl.Remove(null, out var removedAgain));
    Assert.IsNull(removedAgain);
  }

  [Test]
  public void TestGetOrAddExceptionDoesNotPoisonNullEntry() {
    var impl = new NullFriendlyDictionary<string?, string>();

    NUnit.Framework.Assert.Throws<InvalidOperationException>(() =>
        impl.GetOrAdd(null, _ => throw new InvalidOperationException()));

    Assert.AreEqual(0, impl.Count);
    Assert.IsFalse(impl.ContainsKey(null));
    Assert.AreEqual("recovered", impl.GetOrAdd(null, _ => "recovered"));
    Assert.AreEqual(1, impl.Count);
  }

  [Test]
  public void TestConcurrentNullAccess() {
    var impl = new NullFriendlyDictionary<string?, int>();
    Parallel.For(0, 32, i => {
      impl.GetOrAdd(null, _ => 42);
      Assert.AreEqual(42, impl[null]);
    });

    Assert.AreEqual(1, impl.Count);
    Assert.AreEqual(42, impl[null]);
  }
}
