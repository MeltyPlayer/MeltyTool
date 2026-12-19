using System.Collections.Concurrent;

using fin.io;

namespace modl.api;

/// <summary>
///   Lazily indexes .texr files per directory so repeated texture lookups across
///   level models and terrain do not re-walk parent directories on disk.
/// </summary>
internal sealed class TexrFileLookup {
  private readonly ConcurrentDictionary<IReadOnlyTreeDirectory,
      Lazy<IReadOnlyDictionary<string, IReadOnlyTreeFile>>> cache_ = new();

  public IReadOnlyTreeFile? Find(
      string textureName,
      params ReadOnlySpan<IReadOnlyTreeDirectory> directories) {
    foreach (var directory in directories) {
      if (this.GetOrIndexDirectory_(directory)
              .TryGetValue(textureName, out var texrFile)) {
        return texrFile;
      }
    }

    return null;
  }

  public IReadOnlyTreeFile? Find(
      string textureName,
      IReadOnlyList<IReadOnlyTreeDirectory> directories) {
    for (var i = 0; i < directories.Count; ++i) {
      if (this.GetOrIndexDirectory_(directories[i])
              .TryGetValue(textureName, out var texrFile)) {
        return texrFile;
      }
    }

    return null;
  }

  private IReadOnlyDictionary<string, IReadOnlyTreeFile> GetOrIndexDirectory_(
      IReadOnlyTreeDirectory directory)
    => this.cache_.GetOrAdd(
        directory,
        static d => new Lazy<IReadOnlyDictionary<string, IReadOnlyTreeFile>>(
            () => {
              var map = new Dictionary<string, IReadOnlyTreeFile>(
                  StringComparer.OrdinalIgnoreCase);
              foreach (var texrFile in d.GetFilesWithFileType(".texr", true)) {
                map.TryAdd(texrFile.NameWithoutExtension.ToString(), texrFile);
              }
              return map;
            })).Value;
}

