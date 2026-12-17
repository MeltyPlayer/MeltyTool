using System.Linq;

using fin.model;
using fin.util.enumerables;

namespace fin.shaders.glsl;

public interface IModelRequirements {
  public bool HasNormals { get; init; }
  public bool HasTangents { get; init; }

  public uint NumUvs { get; init; }
  public uint NumColors { get; init; }
  public uint NumBones { get; init; }
}

public sealed record ModelRequirements : IModelRequirements {
  public static IModelRequirements FromModel(IReadOnlyModel model)
    => new ModelRequirements(model);

  private ModelRequirements(IReadOnlyModel model) {
    var skin = model.Skin;

    this.HasNormals = skin.Vertices.Any(v => v.TryGetLocalNormal(out _));
    this.HasTangents = skin.Vertices.Any(v => v.TryGetLocalTangent(out _));
    this.NumColors = (uint) skin.Vertices.MaxOrDefault(v => v.ColorCount);
    this.NumUvs = (uint) skin.Vertices.MaxOrDefault(v => v.UvCount);

    this.NumBones = (uint) skin.BoneWeights.MaxOrDefault(b => b.Weights.Count);
  }

  public bool HasNormals { get; init; }
  public bool HasTangents { get; init; }

  public uint NumUvs { get; init; }
  public uint NumColors { get; init; }
  public uint NumBones { get; init; }
}