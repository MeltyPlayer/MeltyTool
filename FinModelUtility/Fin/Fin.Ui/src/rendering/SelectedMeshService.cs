using fin.model;

namespace fin.ui.rendering;

public static class SelectedMeshService {
  public static IReadOnlyMesh? SelectedMesh { get; private set; }
  public static uint SelectionVersion { get; private set; }

  public static event Action<IReadOnlyMesh?>? OnMeshSelected;

  public static void SelectMesh(IReadOnlyMesh? mesh) {
    if (SelectedServiceUtils.SelectableType is SelectableType.MESH ||
        mesh == null) {
      SelectedMesh = mesh;
      ++SelectionVersion;
      OnMeshSelected?.Invoke(mesh);
    }
  }
}