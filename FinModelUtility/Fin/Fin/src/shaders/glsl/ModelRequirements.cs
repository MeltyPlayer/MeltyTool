using System.Collections.Generic;

using fin.data.lists;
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
    => new ModelRequirements(model.Skin);

  public static IModelRequirements FromSkin(IReadOnlySkin skin)
    => new ModelRequirements(skin);

  private ModelRequirements(IReadOnlySkin skin) {
    var vertexSoa = skin.VertexSoa;

    this.HasNormals = (vertexSoa.LocalNormals?.Count ?? 0) > 0;
    this.HasTangents = (vertexSoa.LocalTangents?.Count ?? 0) > 0;
    this.NumColors = GetChannelCount_(vertexSoa.Colors);
    this.NumUvs = GetChannelCount_(vertexSoa.Uvs);

    this.NumBones = (uint) skin.BoneWeights.MaxOrDefault(b => b.Weights.Count);
  }

  private static uint GetChannelCount_<T>(
      IReadOnlyList<IReadOnlySparseList<T>?>? channels) {
    if (channels == null) {
      return 0;
    }

    for (var i = channels.Count - 1; i >= 0; --i) {
      if ((channels[i]?.Count ?? 0) > 0) {
        return (uint) (i + 1);
      }
    }

    return 0;
  }

  public bool HasNormals { get; init; }
  public bool HasTangents { get; init; }

  public uint NumUvs { get; init; }
  public uint NumColors { get; init; }
  public uint NumBones { get; init; }
}