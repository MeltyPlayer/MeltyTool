using fin.data.dictionaries;
using fin.data.indexable;
using fin.image.util;
using fin.math;
using fin.model;
using fin.model.skin;
using fin.model.util;
using fin.shaders.glsl;
using fin.ui.rendering.gl.material;


namespace fin.ui.rendering.gl.model;

public partial class ModelRenderer {
  /// <summary>
  ///   Renderer for all primitives sharing a material in a single mesh.
  /// </summary>
  private sealed class MergedMaterialPrimitivesRenderer : IMaterialRenderer {
    private enum PrimitiveMergeCategory {
      SURFACE,
      LINES,
      LINE_STRIP,
      POINTS,
    }

    private static PrimitiveMergeCategory GetMergeCategory_(
        PrimitiveType primitiveType)
      => primitiveType switch {
          PrimitiveType.LINES      => PrimitiveMergeCategory.LINES,
          PrimitiveType.LINE_STRIP => PrimitiveMergeCategory.LINE_STRIP,
          PrimitiveType.POINTS     => PrimitiveMergeCategory.POINTS,
          _                        => PrimitiveMergeCategory.SURFACE,
      };

    private readonly record struct VisibilityMeshMaterialKey(
        IReadOnlyMaterial? Material,
        PrimitiveMergeCategory Category,
        (IReadOnlyMesh mesh, bool isVisibilityAnimated)? MeshTuple);

    private readonly IGlBufferRenderer bufferRenderer_;
    private readonly bool renderOnlyWhenSelected_;

    public IReadOnlyMesh? Mesh { get; }
    public IReadOnlyMaterial? Material { get; }
    public required int MinPrimitiveIndex { get; init; }
    public required uint InversePriority { get; init; }
    public IGlMaterialShader GlMaterialShader { get; }

    public IReadOnlyMeshVisibilityDictionary? MeshVisibility { get; set; }

    public static MergedMaterialPrimitivesRenderer[] CreateFromPrimitives(
        IGlBufferManager bufferManager,
        IReadOnlyModel model,
        IReadOnlyTextureTransformManager textureTransformManager,
        IReadOnlyTextureSwapManager textureSwapManager,
        IModelRequirements modelRequirements,
        IReadOnlyMeshVisibilityDictionary? meshVisibility) {
      // Gathers up which meshes have visibility toggled on and off.
      var meshesWithVisibilityAnimations = new IndexableSet<IReadOnlyMesh>();
      foreach (var mesh in model.Skin.Meshes) {
        if (meshesWithVisibilityAnimations.Contains(mesh)) {
          continue;
        }

        foreach (var animation in model.AnimationManager.Animations) {
          if (animation.MeshTracks.ContainsKey(mesh)) {
            foreach (var visibilityMesh in mesh.SelfAndChildren()) {
              meshesWithVisibilityAnimations.Add(visibilityMesh);
            }
            break;
          }
        }
      }

      // Exclude meshes hidden by default (or under a hidden parent) from the unconditioned merged pass.
      var hiddenByDefaultMeshes = new IndexableSet<IReadOnlyMesh>();
      var visibilityStack = new Stack<(IReadOnlyMesh mesh, bool parentHidden)>();
      foreach (var rootMesh in model.Skin.RootMeshes) {
        visibilityStack.Push((rootMesh, false));
      }
      while (visibilityStack.TryPop(out var item)) {
        var isHidden = item.parentHidden ||
                       item.mesh.DefaultDisplayState is MeshDisplayState.HIDDEN;
        if (isHidden) {
          hiddenByDefaultMeshes.Add(item.mesh);
        }
        foreach (var subMesh in item.mesh.SubMeshes) {
          visibilityStack.Push((subMesh, isHidden));
        }
      }

      var primitiveMerger = new PrimitiveMerger();
      var mergedMaterialQueue =
          new RenderPriorityOrderedSet<VisibilityMeshMaterialKey>();
      var unmergedMaterialQueue =
          new RenderPriorityOrderedSet<VisibilityMeshMaterialKey>();
      var primitivesByMaterial
          = new ListDictionary<VisibilityMeshMaterialKey, IReadOnlyPrimitive>(
              new SimpleDictionary<VisibilityMeshMaterialKey,
                  List<IReadOnlyPrimitive>>());

      foreach (var mesh in model.Skin.Meshes) {
        var isVisibilityAnimated
            = meshesWithVisibilityAnimations.Contains(mesh);
        var isHiddenByDefault = hiddenByDefaultMeshes.Contains(mesh);

        foreach (var primitive in mesh.Primitives) {
          var isTransparent = (primitive.Material?.GetTransparencyType() ??
                               TransparencyType.OPAQUE) ==
                              TransparencyType.TRANSPARENT;

          var primitiveCategory = GetMergeCategory_(primitive.Type);

          if (!isVisibilityAnimated && !isHiddenByDefault) {
            var key = new VisibilityMeshMaterialKey(
                primitive.Material, primitiveCategory, null);
            primitivesByMaterial.Add(key, primitive);
            mergedMaterialQueue.Add(
                key,
                primitive.Index,
                primitive.InversePriority,
                isTransparent);
          }

          // Need to include this to support rendering meshes when selected or
          // when other meshes are hidden in the viewer.
          if (isVisibilityAnimated || SceneTypeService.IsASingleModel) {
            var key = new VisibilityMeshMaterialKey(
                primitive.Material, primitiveCategory,
                (mesh, isVisibilityAnimated));
            primitivesByMaterial.Add(key, primitive);
            unmergedMaterialQueue.Add(
                key,
                primitive.Index,
                primitive.InversePriority,
                isTransparent);
          }
        }
      }

      var mergedPrimitives = new List<MergedPrimitive>();
      var materialTuples
          = new List<(bool isTransparent, int minPrimitiveIndex, uint
              inversePriority,
              VisibilityMeshMaterialKey key)>();
      var mergedPrimitiveByMaterial
          = new Dictionary<(IReadOnlyMaterial?, PrimitiveMergeCategory),
              MergedPrimitive>();

      foreach (var meshTuple in
               mergedMaterialQueue.Select(t => (t, true))
                                  .Concat(
                                      unmergedMaterialQueue
                                          .Select(t => (t, false)))) {
        var (t, isMerged) = meshTuple;
        var (isTransparent, minPrimitiveIndex, inversePriority, key) = t;

        var materialPrimitives = primitivesByMaterial[key];
        if (!primitiveMerger.TryToMergePrimitives(
                materialPrimitives,
                out var mergedPrimitive)) {
          continue;
        }

        var (material, primitiveCategory, meshInfo) = key;
        if (isMerged) {
          mergedPrimitiveByMaterial[(material, primitiveCategory)] =
              mergedPrimitive;
        } else if (meshInfo?.isVisibilityAnimated is false) {
          mergedPrimitive.Base = mergedPrimitiveByMaterial.TryGetValue(
              (material, primitiveCategory),
              out var baseMergedPrimitive)
              ? baseMergedPrimitive
              : null;
        }

        mergedPrimitives.Add(mergedPrimitive);
        materialTuples.Add((isTransparent, minPrimitiveIndex, inversePriority,
                            key));
      }

      var rendererByMergedPrimitive
          = new Dictionary<MergedPrimitive, MergedMaterialPrimitivesRenderer>();

      return bufferManager
             .CreateRenderers(mergedPrimitives)
             .Select((bufferRenderer, i) => {
               var (isTransparent, minPrimitiveIndex, inversePriority, key)
                   = materialTuples[i];

               var (material, _, visibilityMeshTuple) = key;

               var mergedPrimitive = mergedPrimitives[i];
               var renderer = new MergedMaterialPrimitivesRenderer(
                   textureTransformManager,
                   textureSwapManager,
                   model,
                   modelRequirements,
                   visibilityMeshTuple,
                   mergedPrimitive.Base != null
                       ? rendererByMergedPrimitive[mergedPrimitive.Base]
                           .GlMaterialShader
                       : null,
                   material,
                   bufferRenderer) {
                   IsTransparent = isTransparent,
                   MinPrimitiveIndex = minPrimitiveIndex,
                   InversePriority = inversePriority,
                   MeshVisibility = meshVisibility
               };

               rendererByMergedPrimitive[mergedPrimitive] = renderer;

               return renderer;
             })
             .ToArray();
    }

    public MergedMaterialPrimitivesRenderer(
        IReadOnlyTextureTransformManager textureTransformManager,
        IReadOnlyTextureSwapManager textureSwapManager,
        IReadOnlyModel model,
        IModelRequirements modelRequirements,
        (IReadOnlyMesh mesh, bool isVisibilityAnimated)? meshTuple,
        IGlMaterialShader? existingShader,
        IReadOnlyMaterial? material,
        IGlBufferRenderer bufferRenderer) {
      this.Mesh = meshTuple?.mesh;
      this.renderOnlyWhenSelected_ = meshTuple?.isVisibilityAnimated is false;

      this.Material = material;

      this.GlMaterialShader
          = existingShader ??
            gl.material.GlMaterialShader.FromMaterial(model,
              modelRequirements,
              material,
              textureTransformManager,
              textureSwapManager);

      this.bufferRenderer_ = bufferRenderer;
    }

    ~MergedMaterialPrimitivesRenderer()
      => this.ReleaseUnmanagedResources_();

    public void Dispose() {
      this.ReleaseUnmanagedResources_();
      GC.SuppressFinalize(this);
    }

    private void ReleaseUnmanagedResources_() {
      this.GlMaterialShader?.Dispose();
      this.bufferRenderer_?.Dispose();
    }

    public required bool IsTransparent { get; init; }
    public bool IsSelected
      => (this.Material != null &&
          (SelectedMaterialsService.SelectedMaterials?.Contains(
               this.Material) ??
           false)) ||
         (this.Mesh != null && this.Mesh == SelectedMeshService.SelectedMesh);

    public void Render() {
      // Merged renderers can't hide individual meshes, so while the user has
      // any meshes hidden, draw the per-mesh renderers instead.
      var anyUserHidden = this.MeshVisibility?.AnyUserHidden ?? false;
      if (this.Mesh == null && anyUserHidden) {
        return;
      }

      var isSelected = this.IsSelected;
      if (this.renderOnlyWhenSelected_ && !isSelected && !anyUserHidden) {
        return;
      }

      var isVisible = this.Mesh == null ||
                      (this.MeshVisibility?[this.Mesh] ?? true);
      if (!isVisible) {
        return;
      }

      this.RenderImpl_();
    }

    private void RenderImpl_() {
      this.GlMaterialShader?.Use();

      if (this.Material != null) {
        GlUtil.SetBlendingSeparate(this.Material.ColorBlendEquation,
                                   this.Material.ColorSrcFactor,
                                   this.Material.ColorDstFactor,
                                   this.Material.AlphaBlendEquation,
                                   this.Material.AlphaSrcFactor,
                                   this.Material.AlphaDstFactor,
                                   this.Material.LogicOp);
      } else {
        GlUtil.ResetBlending();
      }

      GlUtil.SetCulling(this.Material?.CullingMode ?? CullingMode.SHOW_BOTH);
      GlUtil.SetDepth(
          this.Material?.DepthMode ?? DepthMode.READ_AND_WRITE,
          this.Material?.DepthCompareType ??
          DepthCompareType.LEqual);
      GlUtil.SetPolygonOffset(this.Material?.IsDecal ?? false);
      GlUtil.SetChannelUpdateMask(this.Material?.UpdateColorChannel ?? true,
                                  this.Material?.UpdateAlphaChannel ?? false);

      this.bufferRenderer_.Render();
    }
  }
}