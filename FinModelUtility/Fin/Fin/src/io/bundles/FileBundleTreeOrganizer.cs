using System;
using System.Collections.Generic;
using System.Threading;

namespace fin.io.bundles;

public interface IFileBundleOrganizer {
  void Add(IFileBundle fileBundle);
}

public sealed class FileBundleTreeOrganizer : IFileBundleOrganizer {
  private readonly Lock addLock_ = new();
  private readonly FileBundleDirectory root_ = new("(root)");

  private readonly Dictionary<IReadOnlyTreeDirectory, IFileBundleDirectory>
      dirToBundleDir_ = new();

  private readonly
      Dictionary<(IReadOnlyTreeDirectory parent, string name),
          IReadOnlyTreeDirectory?>
      existingSubdirCache_ = new();

  public void Add(IFileBundle fileBundle) {
    lock (this.addLock_) {
      this.GetBundleDirectory_(fileBundle).AddFileBundle(fileBundle);
    }
  }

  private IFileBundleDirectory GetOrAddBundleDir_(IReadOnlyTreeDirectory dir) {
    if (this.dirToBundleDir_.TryGetValue(dir, out var bundleDir)) {
      return bundleDir;
    }

    var parentBundleDir = dir.TryGetParent(out var parent)
        ? this.GetOrAddBundleDir_(parent)
        : this.root_;
    bundleDir = parentBundleDir.AddSubdir(dir);
    this.dirToBundleDir_[dir] = bundleDir;
    return bundleDir;
  }

  private IFileBundleDirectory GetBundleDirectory_(IFileBundle fileBundle) {
    IReadOnlyTreeDirectory dir = fileBundle.MainFile.AssertGetParent();
    string? virtualPath = fileBundle.VirtualDirectoryPath;
    if (virtualPath == null) {
      return this.GetOrAddBundleDir_(dir);
    }

    while (dir.TryGetParent(out IReadOnlyTreeDirectory? parent)) {
      dir = parent;
    }

    // Real directories along the path are reused, so bundles are shown
    // alongside any files that are actually there. Once a folder doesn't
    // exist on disk, the rest of the path is virtual.
    IFileBundleDirectory? virtualDir = null;
    foreach (string name in virtualPath.Split('/',
                                              StringSplitOptions
                                                  .RemoveEmptyEntries)) {
      if (virtualDir == null) {
        var cacheKey = (dir, name);
        if (!this.existingSubdirCache_.TryGetValue(cacheKey, out var subdir)) {
          dir.TryToGetExistingSubdir(name, out subdir);
          this.existingSubdirCache_[cacheKey] = subdir;
        }

        if (subdir != null) {
          dir = subdir;
          continue;
        }
      }

      virtualDir = (virtualDir ?? this.GetOrAddBundleDir_(dir))
          .GetOrAddSubdir(name);
    }

    return virtualDir ?? this.GetOrAddBundleDir_(dir);
  }

  public IFileBundleDirectory CleanUpAndGetRoot() {
    this.root_.CleanUpParallel();
    return this.root_;
  }
}

public sealed class FileBundleListOrganizer : IFileBundleOrganizer {
  public List<IFileBundle> List { get; } = [];

  public void Add(IFileBundle fileBundle)
    => this.List.Add(fileBundle);
}