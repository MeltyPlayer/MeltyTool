using System.Collections.Generic;
using System.Linq;

using fin.data.lists;
using fin.language.equations.fixedFunction;
using fin.model;
using fin.util.asserts;

namespace fin.shaders.glsl;

public enum TangentType {
  NOT_PRESENT,
  DEFINED,
  CALCULATED,
}

public interface IShaderRequirements {
  public bool UsesSphericalReflectionMapping { get; }
  public bool UsesLinearReflectionMapping { get; }

  public bool HasNormals { get; }
  public TangentType TangentType { get; }

  public bool[] UsedUvs { get; }
  public bool[] UsedColors { get; }
}

public sealed class ShaderRequirements : IShaderRequirements {
  public static ShaderRequirements FromModelAndMaterial(IReadOnlyModel model,
    IModelRequirements modelRequirements,
    IReadOnlyMaterial? material)
    => new(model, modelRequirements, material);

  private ShaderRequirements(IReadOnlyModel model,
                             IModelRequirements modelRequirements,
                             IReadOnlyMaterial? material) {
    this.UsesSphericalReflectionMapping
        = material?.Textures.Any(t => t.UvType is UvType.SPHERICAL) ?? false;
    this.UsesLinearReflectionMapping
        = material?.Textures.Any(t => t.UvType is UvType.LINEAR) ?? false;

    var vertexSoa = model.Skin.VertexSoa;

    if (modelRequirements.HasNormals) {
      var localNormals = vertexSoa.LocalNormals;
      this.HasNormals = localNormals != null &&
                        model.Skin.Meshes
                             .SelectMany(mesh => mesh.Primitives)
                             .Where(primitive => primitive.Material == material)
                             .SelectMany(primitive => primitive.Vertices)
                             .Any(v => localNormals.Has(v.Index));
    }

    if (modelRequirements.HasTangents) {
      var localTangents = vertexSoa.LocalTangents;
      this.TangentType
          = localTangents != null &&
            model.Skin.Meshes
                 .SelectMany(mesh => mesh.Primitives)
                 .Where(primitive => primitive.Material == material)
                 .SelectMany(primitive => primitive.Vertices)
                 .Any(v => localTangents.Has(v.Index))
              ? TangentType.DEFINED
              : TangentType.NOT_PRESENT;
    }

    if (this.TangentType is TangentType.NOT_PRESENT &&
        material is IReadOnlyFixedFunctionMaterial { NormalTexture: not null }
                    or IReadOnlyStandardMaterial { NormalTexture: not null }) {
      this.TangentType = TangentType.CALCULATED;
    }

    this.UsedUvs = new bool[MaterialConstants.MAX_UVS];
    if (material != null && material is not IReadOnlyFixedFunctionMaterial) {
      foreach (var texture in material.Textures) {
        var uvIndex = texture.UvIndex;
        Asserts.True(HasChannel_(vertexSoa.Uvs, uvIndex),
                     $"Expected material mesh to have at least {uvIndex + 1} UVs!");
        this.UsedUvs[uvIndex] = true;
      }
    }

    this.UsedColors = new bool[MaterialConstants.MAX_COLORS];
    switch (material) {
      case IReadOnlyColorMaterial
           or IReadOnlyNullMaterial
           or IReadOnlyTextureMaterial
           or IReadOnlyStandardMaterial
           or null: {
        this.UsedColors[0] = HasChannel_(vertexSoa.Colors, 0);
        break;
      }
      case IReadOnlyFixedFunctionMaterial fixedFunctionMaterial: {
        var equations = fixedFunctionMaterial.Equations;
        for (var i = 0; i < fixedFunctionMaterial.TextureSources.Count; ++i) {
          var textureSource = fixedFunctionMaterial.TextureSources[i];
          if (textureSource == null) {
            continue;
          }

          if (equations.DoOutputsDependOnTextureSource(i)) {
            if (textureSource.UvType == UvType.STANDARD) {
              var uvIndex = textureSource.UvIndex;
              Asserts.True(HasChannel_(vertexSoa.Uvs, uvIndex),
                           $"Expected material mesh to have at least {uvIndex + 1} UVs!");
              this.UsedUvs[uvIndex] = true;
            }
          }
        }

        var normalTexture = fixedFunctionMaterial.NormalTexture;
        if (normalTexture != null) {
          var uvIndex = normalTexture.UvIndex;
          Asserts.True(HasChannel_(vertexSoa.Uvs, uvIndex),
                       $"Expected material mesh to have at least {uvIndex + 1} UVs!");
          this.UsedUvs[uvIndex] = true;
        }

        for (var i = 0; i < this.UsedColors.Length; ++i) {
          if (equations.DoOutputsDependOn([
                  FixedFunctionSource.VERTEX_COLOR_0 + i,
                  FixedFunctionSource.VERTEX_ALPHA_0 + i
              ])) {
            Asserts.True(HasChannel_(vertexSoa.Colors, i),
                         $"Expected material mesh to have at least {i + 1} vertex colors!");
            this.UsedColors[i] = true;
          }
        }

        break;
      }
    }
  }

  private static bool HasChannel_<T>(
      IReadOnlyList<IReadOnlySparseList<T>?>? channels,
      int index)
    => channels != null &&
       (uint) index < (uint) channels.Count &&
       (channels[index]?.Count ?? 0) > 0;

  public bool UsesSphericalReflectionMapping { get; }
  public bool UsesLinearReflectionMapping { get; }
  public bool HasNormals { get; }
  public TangentType TangentType { get; }
  public bool[] UsedUvs { get; }
  public bool[] UsedColors { get; }
}