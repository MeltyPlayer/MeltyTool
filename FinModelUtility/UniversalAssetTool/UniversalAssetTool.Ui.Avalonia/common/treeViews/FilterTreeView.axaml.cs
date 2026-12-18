using System;

using Avalonia.Controls;
using Avalonia.Threading;

using fin.ui.avalonia.controls;

namespace uni.ui.avalonia.common.treeViews;

public partial class FilterTreeView : BUserControl<IFilterTreeViewViewModel> {
  private readonly DispatcherTimer filterDebounceTimer_;

  public FilterTreeView() {
    this.InitializeComponent();
    if (Design.IsDesignMode) {
      this.ViewModel = new FileBundleTreeViewModelForDesigner();
    }

    this.filterDebounceTimer_ = new DispatcherTimer {
        Interval = TimeSpan.FromMilliseconds(150),
    };
    this.filterDebounceTimer_.Tick += (_, _) => {
      this.filterDebounceTimer_.Stop();
      (this.DataContext as IFilterTreeViewViewModel)?.UpdateFilter(
          this.autocompleteTextbox_.Text);
    };

    this.DetachedFromVisualTree += (_, _) => this.filterDebounceTimer_.Stop();

    this.autocompleteTextbox_.TextChanged
        += this.AutocompleteTextbox_OnTextChanged;
  }

  private void AutocompleteTextbox_OnTextChanged(
      object? sender,
      TextChangedEventArgs e) {
    if (string.IsNullOrEmpty(this.autocompleteTextbox_.Text)) {
      this.filterDebounceTimer_.Stop();
      (this.DataContext as IFilterTreeViewViewModel)?.UpdateFilter(null);
      return;
    }

    this.filterDebounceTimer_.Stop();
    this.filterDebounceTimer_.Start();
  }
}