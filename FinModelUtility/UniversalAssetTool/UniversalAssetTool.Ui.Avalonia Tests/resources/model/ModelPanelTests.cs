using System.Linq;

using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.VisualTree;

using fin.model.impl;
using fin.ui.rendering;

using uni.ui.avalonia.helpers;

using Assert = NUnit.Framework.Assert;

namespace uni.ui.avalonia.resources.model;

public sealed class ModelPanelTests {
  [AvaloniaTest]
  public void TestSwitchingModelsResetsMaterialSelectionHighlight() {
    SelectedServiceUtils.SelectableType = SelectableType.NONE;

    var modelA = ModelImpl.CreateForViewer();
    var matA = modelA.MaterialManager.AddNullMaterial();
    matA.Name = "MatA";

    var modelB = ModelImpl.CreateForViewer();
    var matB = modelB.MaterialManager.AddNullMaterial();
    matB.Name = "MatB";

    var modelPanel = ModelPanel.Bootstrap(
        new ModelPanelViewModel { Model = modelA });

    var tabs = modelPanel.GetVisualDescendants().OfType<TabControl>().Single();
    tabs.SelectedIndex = 4; // Materials tab

    Assert.That(SelectedServiceUtils.SelectableType,
                Is.EqualTo(SelectableType.MATERIAL));
    Assert.That(SelectedMaterialsService.SelectedMaterials, Is.Not.Null);
    Assert.That(SelectedMaterialsService.SelectedMaterials!.Contains(matA),
                Is.True);

    modelPanel.DataContext = new ModelPanelViewModel { Model = modelB };

    Assert.That(tabs.SelectedIndex, Is.EqualTo(0));
    Assert.That(SelectedServiceUtils.SelectableType,
                Is.EqualTo(SelectableType.NONE));
    Assert.That(SelectedMaterialsService.SelectedMaterials, Is.Null);
  }
}

