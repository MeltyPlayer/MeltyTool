using System;
using System.ComponentModel;
using System.Drawing;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Threading;

using fin.image;
using fin.model;
using fin.ui;
using fin.ui.avalonia.controls;
using fin.ui.avalonia.images;

using ReactiveUI;

using uni.ui.avalonia.resources.model;

using Bitmap = Avalonia.Media.Imaging.Bitmap;

namespace uni.ui.avalonia.resources.texture;

public sealed class TexturePreviewViewModelForDesigner : TexturePreviewViewModel {
  public TexturePreviewViewModelForDesigner() {
    this.Texture = ModelDesignerUtil.CreateStubTexture(32, 48);
    this.ImageMargin = new Thickness(10);
  }
}

public class TexturePreviewViewModel : BViewModel {
  private static readonly Bitmap missingImage_
      = FinImage.Create1x1FromColor(Color.Magenta).AsAvaloniaImage();

  private int loadVersion_;
  private bool hasRequestedLoad_;

  public required IReadOnlyTexture? Texture {
    get;
    set {
      this.RaiseAndSetIfChanged(ref field, value);
      ++this.loadVersion_;
      this.hasRequestedLoad_ = false;
      this.Image = null;
      this.ImageAsync = null;
    }
  }

  public void EnsureImageLoaded() {
    if (this.hasRequestedLoad_) {
      return;
    }

    this.hasRequestedLoad_ = true;
    var texture = this.Texture;
    var expectedVersion = this.loadVersion_;
    this.ImageAsync = Dispatcher.UIThread.InvokeAsync(() => {
      var bitmap = texture?.AsMergedMipmapAvaloniaImage() ?? missingImage_;
      if (this.loadVersion_ == expectedVersion) {
        this.Image = bitmap;
      }

      return bitmap;
    });
  }

  protected Bitmap? Image {
    get;
    set => this.RaiseAndSetIfChanged(ref field, value);
  }

  public DispatcherOperation<Bitmap>? ImageAsync { get; set; }

  public Thickness ImageMargin {
    get;
    set => this.RaiseAndSetIfChanged(ref field, value);
  }
}

public partial class TexturePreview : BUserControl<TexturePreviewViewModel> {
  private bool isAttached_;
  private TexturePreviewViewModel? subscribedViewModel_;

  public TexturePreview() {
    this.InitializeComponent();
  }

  protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) {
    base.OnAttachedToVisualTree(e);
    this.isAttached_ = true;
    this.UpdateSubscription_();
  }

  protected override void OnDetachedFromVisualTree(
      VisualTreeAttachmentEventArgs e) {
    this.isAttached_ = false;
    this.Unsubscribe_();
    base.OnDetachedFromVisualTree(e);
  }

  protected override void OnDataContextChanged(EventArgs e) {
    base.OnDataContextChanged(e);
    this.UpdateSubscription_();
  }

  private void UpdateSubscription_() {
    this.Unsubscribe_();
    if (!this.isAttached_ ||
        this.DataContext is not TexturePreviewViewModel vm) {
      return;
    }

    this.subscribedViewModel_ = vm;
    vm.PropertyChanged += this.OnViewModelPropertyChanged_;
    vm.EnsureImageLoaded();
  }

  private void Unsubscribe_() {
    if (this.subscribedViewModel_ != null) {
      this.subscribedViewModel_.PropertyChanged
          -= this.OnViewModelPropertyChanged_;
      this.subscribedViewModel_ = null;
    }
  }

  private void OnViewModelPropertyChanged_(
      object? sender,
      PropertyChangedEventArgs e) {
    if (this.isAttached_ &&
        e.PropertyName == nameof(TexturePreviewViewModel.Texture) &&
        sender is TexturePreviewViewModel vm) {
      vm.EnsureImageLoaded();
    }
  }

  private async void CopyToClipboard_(object? sender, RoutedEventArgs e) {
    var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
    if (clipboard == null ||
        this.DataContext is not TexturePreviewViewModel vm) {
      return;
    }

    vm.EnsureImageLoaded();
    var bitmapTask = vm.ImageAsync?.GetTask();
    var bitmap = bitmapTask != null ? await bitmapTask : null;
    await clipboard.SetBitmapAsync(bitmap);
  }
}