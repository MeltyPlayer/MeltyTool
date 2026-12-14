using System;
using System.Collections.Generic;
using System.Linq;

using Avalonia.Controls;

using fin.data.dictionaries;
using fin.model;
using fin.scene;
using fin.ui;
using fin.ui.avalonia.controls;
using fin.ui.rendering;

using ReactiveUI;

using uni.ui.avalonia.resources.model.materials;
using uni.ui.avalonia.resources.scene.areas;
using uni.ui.avalonia.resources.texture;

namespace uni.ui.avalonia.resources.scene;

public sealed class ScenePanelViewModelForDesigner : ScenePanelViewModel {
  public ScenePanelViewModelForDesigner() {
    this.Scene = SceneDesignerUtil.CreateStubScene();
  }
}

public class ScenePanelViewModel : BViewModel {
  public IReadOnlyScene Scene {
    get;
    set {
      this.RaiseAndSetIfChanged(ref field, value);
      this.AreasPanel = new AreasPanelViewModel { Scene = value, };
      this.FilesPanel = new FilesPanelViewModel(value);

      var models = value.EnumerateAllDistinctModels().ToArray();

      this.MaterialsPanel = new MaterialsPanelViewModel {
          ModelsAndMaterials
              = models
                  .ToListDictionary(
                      m => m,
                      m => (IEnumerable<IReadOnlyMaterial?>) m
                          .MaterialManager.All),
      };
      this.TexturesPanel = new TexturesPanelViewModel {
          ModelsAndTextures
              = models
                  .ToListDictionary(
                      m => m,
                      m => (IEnumerable<IReadOnlyTexture>) m.MaterialManager
                          .Textures),
      };
    }
  }

  public AreasPanelViewModel AreasPanel {
    get;
    private set => this.RaiseAndSetIfChanged(ref field, value);
  }

  public MaterialsPanelViewModel MaterialsPanel {
    get;
    private set => this.RaiseAndSetIfChanged(ref field, value);
  }

  public TexturesPanelViewModel TexturesPanel {
    get;
    private set => this.RaiseAndSetIfChanged(ref field, value);
  }

  public FilesPanelViewModel FilesPanel {
    get;
    private set => this.RaiseAndSetIfChanged(ref field, value);
  }
}

public partial class ScenePanel : BUserControl<ScenePanelViewModel> {
  public ScenePanel() {
    this.InitializeComponent();
  }

  protected override void OnDataContextChanged(EventArgs e) {
    base.OnDataContextChanged(e);
    if (this.ModelTabs != null) {
      this.ModelTabs.SelectedIndex = 0;
    }
  }

  private void ClearSelectedItemsWhenTabChanged_(
      object? sender,
      SelectionChangedEventArgs e) {
    if (e.Source != this.ModelTabs) {
      return;
    }

    ISelectablePanelViewModel? selectedPanel = null;
    var viewModel = this.ViewModel;

    if (e.AddedItems.Count > 0) {
      if (e.AddedItems[0] is TabItem item) {
        var header = item.Header;

        if (header == this.AreasTabHeader) {
          selectedPanel = viewModel.AreasPanel;
        }

        if (header == this.MaterialsTabHeader) {
          selectedPanel = viewModel.MaterialsPanel;
        }

        if (header == this.TexturesTabHeader) {
          selectedPanel = viewModel.TexturesPanel;
        }
      }
    }

    SelectedServiceUtils.SelectableType
        = selectedPanel?.Type ?? SelectableType.NONE;
    selectedPanel?.ReselectSelectedElementViaService();
  }
}