using Avalonia;
using Avalonia.Controls;

using fin.util.asserts;

using uni.ui.avalonia.helpers;

namespace uni.ui.avalonia.resources;

internal static class FilesPanelExtensions {
  extension(FilesPanel filesPanel) {
    public IEnumerable<string> GetAllPaths() {
      var itemsControl = filesPanel.Single<ItemsControl>();
      return itemsControl.All<SelectableTextBlock>()
                         .OrderBy(t => t.TranslatePoint(default, itemsControl)?.Y ?? 0)
                         .Select(t => t.Text.AssertNonnull());
    }
  }
}