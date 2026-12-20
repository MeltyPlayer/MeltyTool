using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.NUnit;

using uni.ui.avalonia.helpers;

using Assert = NUnit.Framework.Assert;

namespace uni.ui.avalonia.common;

public class KeyValueGridTests {
  [AvaloniaTest]
  public void TestRendersAlignedRowsAndNullPlaceholder() {
    KeyValueGridViewModel vm = new KeyValueGridViewModelForDesigner();
    var grid = KeyValueGrid.Bootstrap(vm);
    grid.Width = 300;
    grid.Height = 600;
    grid.UpdateLayout();

    var itemsControl = grid.Single<ItemsControl>();
    var valueBlocks = itemsControl.All<SelectableTextBlock>().ToArray();

    Assert.That(valueBlocks.Length, Is.EqualTo(6));
    Assert.That(valueBlocks[0].Text, Is.EqualTo("Bar"));
    Assert.That(valueBlocks[2].Text, Is.EqualTo("—"));
    Assert.That(valueBlocks[2].Classes.Contains("empty"), Is.True);
    Assert.That(valueBlocks[0].Classes.Contains("empty"), Is.False);

    // Every value column should align horizontally via SharedSizeGroup="Key".
    var expectedX = valueBlocks[0].TranslatePoint(default, grid)?.X ?? -1;
    Assert.That(expectedX, Is.GreaterThan(0));
    foreach (var block in valueBlocks) {
      var x = block.TranslatePoint(default, grid)?.X ?? -1;
      Assert.That(x, Is.EqualTo(expectedX).Within(0.1));
      Assert.That(block.Bounds.Right, Is.LessThanOrEqualTo(300));
    }

    // Items should align at the top of the viewport, not the bottom.
    var firstY = valueBlocks[0].TranslatePoint(default, grid)?.Y ?? -1;
    Assert.That(firstY, Is.GreaterThanOrEqualTo(0).And.LessThan(20));

    // Long unwrappable string should wrap vertically within 300px width.
    Assert.That(valueBlocks[4].Bounds.Height,
                Is.GreaterThan(valueBlocks[0].Bounds.Height));
  }

  [AvaloniaTest]
  public void TestUpdatesRowsWhenKeyValuePairsReplaced() {
    var vm = new KeyValueGridViewModel {
        KeyValuePairs = [("First", "1"), ("Second", null)],
    };
    var grid = KeyValueGrid.Bootstrap(vm);
    grid.UpdateLayout();

    var valueBlocks = grid.Single<ItemsControl>().All<SelectableTextBlock>().ToArray();
    Assert.That(valueBlocks.Select(b => b.Text), Is.EqualTo(["1", "—"]));

    vm.KeyValuePairs = [("Updated", "42")];
    grid.UpdateLayout();

    valueBlocks = grid.Single<ItemsControl>().All<SelectableTextBlock>().ToArray();
    Assert.That(valueBlocks.Select(b => b.Text), Is.EqualTo(["42"]));
  }
}

