using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

using Avalonia.Controls;
using Avalonia.Interactivity;

using fin.model;
using fin.ui;
using fin.ui.avalonia.controls;
using fin.util.strings;

using Material.Icons;

using ReactiveUI;

using uni.ui.avalonia.resources.model;

namespace uni.ui.avalonia.resources.animation;

public sealed class AnimationListViewModelForDesigner
    : AnimationListViewModel {
  public AnimationListViewModelForDesigner() {
    this.Animations = ModelDesignerUtil.CreateStubModel()
                                       .AnimationManager
                                       .Animations;
  }
}

public class AnimationListViewModel : BViewModel {
  public required IReadOnlyList<IReadOnlyAnimation>? Animations {
    get;
    set {
      this.RaiseAndSetIfChanged(ref field, value);
      this.AnimationViewModels = new ObservableCollection<AnimationViewModel>(
          value?.Select(a => new AnimationViewModel
                            { Animation = a })
               .OrderBy(
                   a => a.Animation.Name,
                   StringUtil.NaturalSortInstance) ??
          Enumerable.Empty<AnimationViewModel>());
    }
  }

  public ObservableCollection<AnimationViewModel> AnimationViewModels {
    get;
    private set {
      this.RaiseAndSetIfChanged(ref field, value);
      this.SelectedAnimationViewModel
          = this.AnimationViewModels.FirstOrDefault();
    }
  }

  public AnimationViewModel? SelectedAnimationViewModel {
    get;
    set => this.RaiseAndSetIfChanged(
        ref field,
        value);
  }

  public void SelectAnimation(IReadOnlyAnimation? animation) {
    if (animation == null) {
      return;
    }

    var match = this.AnimationViewModels.FirstOrDefault(
        vm => ReferenceEquals(vm.Animation, animation));
    if (match != null) {
      this.SelectedAnimationViewModel = match;
    }
  }
}

public sealed class AnimationViewModel : BViewModel {
  public required IReadOnlyAnimation Animation {
    get;
    set {
      this.RaiseAndSetIfChanged(ref field, value);

      var frameCount = value.FrameCount;
      this.Icon = frameCount switch {
          > 1 => MaterialIconKind.AnimationOutline,
          1   => MaterialIconKind.Numeric1BoxOutline,
          0   => MaterialIconKind.Numeric0BoxOutline,
          _   => throw new ArgumentOutOfRangeException()
      };
    }
  }

  public MaterialIconKind Icon {
    get;
    private set => this.RaiseAndSetIfChanged(ref field, value);
  }
}

public partial class AnimationList : BUserControl<AnimationListViewModel> {
  public AnimationList() {
    this.InitializeComponent();
  }

  public static readonly RoutedEvent<AnimationSelectedEventArgs>
      AnimationSelectedEvent =
          RoutedEvent.Register<AnimationList, AnimationSelectedEventArgs>(
              nameof(AnimationSelected),
              RoutingStrategies.Direct);

  public event EventHandler<AnimationSelectedEventArgs> AnimationSelected {
    add => this.AddHandler(AnimationSelectedEvent, value);
    remove => this.RemoveHandler(AnimationSelectedEvent, value);
  }

  protected void SelectingItemsControl_OnSelectionChanged(
      object? sender,
      SelectionChangedEventArgs e) {
    if (e.AddedItems.Count == 0 ||
        e.AddedItems[0] is not AnimationViewModel
            selectedAnimationViewModel) {
      return;
    }

    this.RaiseEvent(new AnimationSelectedEventArgs {
        RoutedEvent = AnimationSelectedEvent,
        Animation = selectedAnimationViewModel
    });
  }
}

public sealed class AnimationSelectedEventArgs : RoutedEventArgs {
  public required AnimationViewModel Animation { get; init; }
}