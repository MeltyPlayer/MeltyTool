using System.Collections.Generic;

using fin.ui;
using fin.ui.avalonia.controls;

using ReactiveUI;

namespace uni.ui.avalonia.common;

public sealed class KeyValueGridViewModelForDesigner
    : KeyValueGridViewModel {
  public KeyValueGridViewModelForDesigner() {
    this.KeyValuePairs = [
        ("Foo", "Bar"),
        ("Number", 123),
        ("Null", null),
        ("Long wrappable text",
         "This is very long text that could theoretically wrap at any of the spaces."),
        ("Long unwrappable text",
         "Thisisverylongtextthatcannotwrapbecausetherearenospaces."),
        ("Newline text",
         "This text\nhas some newlines\nthat should be shown."),
    ];
  }
}

public class KeyValueGridViewModel : BViewModel {
  public IReadOnlyList<KeyValuePairViewModel> KeyValuePairs {
    get;
    set => this.RaiseAndSetIfChanged(ref field, value);
  } = [];
}

public sealed record KeyValuePairViewModel(string Key, string? Value) {
  public string DisplayValue => this.Value ?? "—";
  public bool IsNull => this.Value == null;

  public static implicit operator KeyValuePairViewModel(
      (string key, object? value) tuple)
    => new(tuple.key, tuple.value?.ToString());
}

public partial class KeyValueGrid : BUserControl<KeyValueGridViewModel> {
  public KeyValueGrid() {
    this.InitializeComponent();
  }
}