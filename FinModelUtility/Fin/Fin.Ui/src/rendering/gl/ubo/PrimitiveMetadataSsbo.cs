using fin.model;
using fin.shaders.glsl;
using fin.ui.rendering.gl.ssbo;
using fin.ui.rendering.gl.ubo;

namespace fin.ui.rendering.gl;

public sealed class PrimitiveMetadataSsbo {
  private readonly IReadOnlyList<IReadOnlyPrimitive> primitives_;

  private uint materialsSelectionVersion_;
  private uint meshSelectionVersion_;

  private readonly int bufferSize_;
  private readonly GlSsbo impl_;

  private bool isDirty_ = true;

  public PrimitiveMetadataSsbo(IReadOnlyList<IReadOnlyPrimitive> primitives) {
    this.primitives_ = primitives;

    this.bufferSize_ = 4 * primitives.Sum(GetSubPrimitiveCount_);
    this.impl_ = new(this.bufferSize_,
                     GlslConstants.UBO_PRIMITIVE_METADATA_BINDING_INDEX);
  }

  ~PrimitiveMetadataSsbo() => this.ReleaseUnmanagedResources_();

  public void Dispose() {
    this.ReleaseUnmanagedResources_();
    GC.SuppressFinalize(this);
  }

  private void ReleaseUnmanagedResources_() => this.impl_.Dispose();

  private void UpdateData_() {
    var selectedMaterials = SelectedMaterialsService.SelectedMaterials;
    var selectedMesh = SelectedMeshService.SelectedMesh;
    var buffer = this.impl_.Buffer;
    var offset = 0;
    foreach (var primitive in this.primitives_) {
      var isSelectedByMaterial =
          primitive.Material != null &&
          (selectedMaterials?.Contains(primitive.Material) ?? false);
      var isSelectedByMesh
          = ReferenceEquals(primitive.Mesh, selectedMesh);
      for (var i = 0; i < GetSubPrimitiveCount_(primitive); ++i) {
        UboUtil.AppendBool(
            buffer,
            ref offset,
            isSelectedByMaterial || isSelectedByMesh);
      }
    }

    this.impl_.Flush();
  }

  public void Bind() {
    var materialsSelectionVersion = SelectedMaterialsService.SelectionVersion;
    var meshSelectionVersion = SelectedMeshService.SelectionVersion;
    if (this.isDirty_ ||
        this.materialsSelectionVersion_ != materialsSelectionVersion ||
        this.meshSelectionVersion_ != meshSelectionVersion) {
      this.isDirty_ = false;
      this.materialsSelectionVersion_ = materialsSelectionVersion;
      this.meshSelectionVersion_ = meshSelectionVersion;
      this.UpdateData_();
    }

    this.impl_.Bind();
  }

  private static int GetSubPrimitiveCount_(IReadOnlyPrimitive primitive)
    => primitive.Type switch {
        PrimitiveType.TRIANGLE_STRIP or PrimitiveType.TRIANGLE_FAN
            => primitive.Vertices.Count - 2,
        PrimitiveType.LINE_STRIP => primitive.Vertices.Count - 1,
        PrimitiveType.POINTS     => primitive.Vertices.Count,
        PrimitiveType.LINES      => primitive.Vertices.Count / 2,
        PrimitiveType.TRIANGLES  => primitive.Vertices.Count / 3,
        PrimitiveType.QUADS      => primitive.Vertices.Count / 4,
        PrimitiveType.QUAD_STRIP => (primitive.Vertices.Count - 2) / 2,
        _                        => throw new ArgumentOutOfRangeException()
    };
}