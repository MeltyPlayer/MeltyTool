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
    => w3d.Blocks.Select(b => b.Data).OfType<TBlockData>();

  public bool TryToGetByNameAndType<TBlockData>(
    string name,
    out TBlockData data)
    where TBlockData : INamedBlockData
    => w3d.Blocks.Select(b => b.Data)
          .OfType<TBlockData>()
          .Where(b => b.Name == name)
          .TryGetSingle(out data);
}