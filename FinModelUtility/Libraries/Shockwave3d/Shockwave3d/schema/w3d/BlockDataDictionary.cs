using fin.util.linq;

namespace shockwave3d.schema.w3d;

public interface IBlockDataDictionary {
  IEnumerable<TBlockData> GetAllOfType<TBlockData>()
    where TBlockData : IBlockData;

  bool TryToGetByNameAndType<TBlockData>(string name, out TBlockData data)
    where TBlockData : INamedBlockData;
}

public sealed class BlockDataDictionary(W3d w3d) : IBlockDataDictionary {
  public IEnumerable<TBlockData> GetAllOfType<TBlockData>()
    where TBlockData : IBlockData
    => typeof(TBlockData) switch {
        var t when t == typeof(MaterialBlockData)
            => (IEnumerable<TBlockData>) w3d.Materials,
        var t when t == typeof(TextureDeclarationBlockData)
            => (IEnumerable<TBlockData>) w3d.TextureDeclarations,
        var t when t == typeof(TextureDataBlockData)
            => (IEnumerable<TBlockData>) w3d.TextureDatas,
        var t when t == typeof(ShaderBlockData)
            => (IEnumerable<TBlockData>) w3d.Shaders,
        var t when t == typeof(MeshDeclarationBlockData)
            => (IEnumerable<TBlockData>) w3d.MeshDeclarations,
        var t when t == typeof(ModelBBlockData)
            => (IEnumerable<TBlockData>) w3d.ModelBs,
        var t when t == typeof(MeshBlockData)
            => (IEnumerable<TBlockData>) w3d.Meshes,
        var t when t == typeof(LineNodeBlockData)
            => (IEnumerable<TBlockData>) w3d.LineNodes,
        var t when t == typeof(LightBlockData)
            => (IEnumerable<TBlockData>) w3d.Lights,
        var t when t == typeof(NodeBlockData)
            => (IEnumerable<TBlockData>) w3d.Nodes,
        var t when t == typeof(CameraBlockData)
            => (IEnumerable<TBlockData>) w3d.Cameras,
        _ => w3d.Chunks.Select(c => c.Value).OfType<TBlockData>(),
    };

  public bool TryToGetByNameAndType<TBlockData>(
    string name,
    out TBlockData data)
    where TBlockData : INamedBlockData
    => this.GetAllOfType<TBlockData>()
           .Where(b => b.Name == name)
           .TryGetFirst(out data);
}