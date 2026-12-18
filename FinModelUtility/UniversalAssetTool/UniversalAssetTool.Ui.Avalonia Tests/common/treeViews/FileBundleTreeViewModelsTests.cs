using Avalonia.Headless.NUnit;

using fin.audio.io.importers.ogg;
using fin.io;
using fin.io.bundles;

using grezzo.api;

using NUnit.Framework;

using Assert = NUnit.Framework.Assert;

namespace uni.ui.avalonia.common.treeViews;

public sealed class FileBundleTreeViewModelsTests {
  [Test]
  public void TestLazyFilteredSubNodesDefersCreationAndRespectsActiveFilter() {
    var cat = new FileBundleLeafNode("Cat", new OggAudioFileBundle(new FinFile("root/cat.ogg")));
    var lion = new FileBundleLeafNode("Lion", new OggAudioFileBundle(new FinFile("root/lion.ogg")));
    var subDir = new FileBundleDirectoryNode("Mammals", [cat, lion]);
    var rootDir = new FileBundleDirectoryNode("Animals", [subDir]);

    var autoComplete = FileBundleTreeViewModel.BuildAutoCompleteItems([rootDir]);
    Assert.That(autoComplete, Has.Member("Animals"));
    Assert.That(autoComplete, Has.Member("Mammals"));

    // BuildAutoCompleteItems must not materialize FilteredSubNodes on collapsed directories.
    Assert.That(rootDir.HasMaterializedFilteredSubNodes, Is.False);
    Assert.That(subDir.HasMaterializedFilteredSubNodes, Is.False);

    var filter = FileBundleFilter.FromText("lion");
    rootDir.Filter = filter;
    Assert.That(rootDir.InFilter, Is.True);
    Assert.That(subDir.InFilter, Is.True);
    Assert.That(cat.InFilter, Is.False);
    Assert.That(lion.InFilter, Is.True);

    // Setting Filter must still leave collapsed subdirectories unmaterialized.
    Assert.That(rootDir.HasMaterializedFilteredSubNodes, Is.False);
    Assert.That(subDir.HasMaterializedFilteredSubNodes, Is.False);

    // Accessing FilteredSubNodes later attaches the active filter immediately.
    var visible = (IReadOnlyList<INode<IFileBundle>>) subDir.FilteredSubNodes!;
    Assert.That(subDir.HasMaterializedFilteredSubNodes, Is.True);
    Assert.That(visible.Count, Is.EqualTo(1));
    Assert.That(visible[0], Is.SameAs(lion));

    // Resetting the filter restores all items.
    rootDir.Filter = null;
    Assert.That(visible.Count, Is.EqualTo(2));
  }

  [AvaloniaTest]
  public void TestViewModelUpdateFilterMatchesMultiFileAndMultiToken() {
    var modelFile = new FinFile("chars/link/hero.cmb");
    var animFile = new FinFile("chars/link/idle_swing.csab");
    var bundle = new CmbModelFileBundle(modelFile, [animFile]);

    var leaf = new FileBundleLeafNode("hero.cmb", bundle);
    var dir = new FileBundleDirectoryNode("link", [leaf]);
    var vm = new FileBundleTreeViewModel([dir]);

    // Multi-token across bundle path and extra animation file
    vm.UpdateFilter("link idle_swing");
    Assert.That(dir.InFilter, Is.True);
    Assert.That(leaf.InFilter, Is.True);
    Assert.That(vm.FilteredNodes.Count, Is.EqualTo(1));

    vm.UpdateFilter("link nonexistent_token");
    Assert.That(leaf.InFilter, Is.False);
    Assert.That(dir.InFilter, Is.False);
    Assert.That(vm.FilteredNodes.Count, Is.EqualTo(0));

    vm.UpdateFilter(null);
    Assert.That(dir.InFilter, Is.True);
    Assert.That(leaf.InFilter, Is.True);
    Assert.That(vm.FilteredNodes.Count, Is.EqualTo(1));
  }

  [AvaloniaTest]
  public void TestDeferAutoCompleteStartsEmptyAndCanBePopulatedLater() {
    var leaf = new FileBundleLeafNode(
        "hero.cmb",
        new CmbModelFileBundle(new FinFile("chars/link/hero.cmb")));
    var dir = new FileBundleDirectoryNode("link", [leaf]);

    var vm = new FileBundleTreeViewModel([dir], deferAutoComplete: true);
    Assert.That(vm.AutoCompleteItems, Is.Empty);

    var items = FileBundleTreeViewModel.BuildAutoCompleteItems([dir]);
    vm.AutoCompleteItems = items;
    Assert.That(vm.AutoCompleteItems, Has.Member("link"));
  }
}

