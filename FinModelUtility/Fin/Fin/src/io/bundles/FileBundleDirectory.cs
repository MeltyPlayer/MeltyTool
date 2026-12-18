using System.Collections.Generic;
using System.Threading.Tasks;

using fin.util.strings;

namespace fin.io.bundles;

public interface IFileBundleDirectory {
  IReadOnlyTreeDirectory? Directory { get; }
  string Name { get; }

  IReadOnlyList<IFileBundleDirectory> Subdirs { get; }
  IReadOnlyList<IFileBundle> FileBundles { get; }

  IFileBundleDirectory AddSubdir(IReadOnlyTreeDirectory directory);
  IFileBundleDirectory AddSubdir(string name);
  IFileBundleDirectory GetOrAddSubdir(string name);
  void AddFileBundle(IFileBundle fileBundle);

  void CleanUp();
}

public sealed class FileBundleDirectory : IFileBundleDirectory {
  private readonly List<IFileBundleDirectory> subdirs_ = [];
  private readonly List<IFileBundle> fileBundles_ = [];
  private Dictionary<string, IFileBundleDirectory>? virtualSubdirsByName_;

  public FileBundleDirectory(IReadOnlyTreeDirectory? directory) {
    this.Directory = directory;
    this.Name = directory.Name.ToString();
  }

  public FileBundleDirectory(string name) {
    this.Name = name;
  }

  public IReadOnlyTreeDirectory? Directory { get; }
  public string Name { get; }

  public IReadOnlyList<IFileBundleDirectory> Subdirs => this.subdirs_;
  public IReadOnlyList<IFileBundle> FileBundles => this.fileBundles_;

  public IFileBundleDirectory AddSubdir(IReadOnlyTreeDirectory directory) {
    var subdir = new FileBundleDirectory(directory);
    this.subdirs_.Add(subdir);
    return subdir;
  }

  public IFileBundleDirectory AddSubdir(string name) {
    var subdir = new FileBundleDirectory(name);
    this.subdirs_.Add(subdir);
    this.virtualSubdirsByName_?.TryAdd(name, subdir);
    return subdir;
  }

  /// <summary>
  ///   Gets the virtual (not backed by a directory) subdir with the given
  ///   name, adding it if it doesn't exist yet.
  /// </summary>
  public IFileBundleDirectory GetOrAddSubdir(string name) {
    if (this.virtualSubdirsByName_ == null) {
      this.virtualSubdirsByName_ =
          new Dictionary<string, IFileBundleDirectory>();
      foreach (var existing in this.subdirs_) {
        if (existing.Directory == null) {
          this.virtualSubdirsByName_.TryAdd(existing.Name, existing);
        }
      }
    }

    if (this.virtualSubdirsByName_.TryGetValue(name, out var subdir)) {
      return subdir;
    }

    return this.AddSubdir(name);
  }

  public void AddFileBundle(IFileBundle fileBundle)
    => this.fileBundles_.Add(fileBundle);

  public void CleanUp() => this.CleanUp_(parallelDepth: 0);

  internal void CleanUpParallel() => this.CleanUp_(parallelDepth: 2);

  private void CleanUp_(int parallelDepth) {
    if (this.subdirs_.Count == 1) {
      var onlySubdir = this.subdirs_[0];
      if (onlySubdir is FileBundleDirectory concreteOnlySubdir) {
        concreteOnlySubdir.CleanUp_(parallelDepth);
      } else {
        onlySubdir.CleanUp();
      }
    } else if (this.subdirs_.Count > 1 && parallelDepth > 0) {
      var nextDepth = parallelDepth - 1;
      Parallel.ForEach(
          this.subdirs_,
          subdir => {
            if (subdir is FileBundleDirectory concreteSubdir) {
              concreteSubdir.CleanUp_(nextDepth);
            } else {
              subdir.CleanUp();
            }
          });
    } else {
      foreach (var subdir in this.subdirs_) {
        subdir.CleanUp();
      }
    }

    for (var i = this.subdirs_.Count - 1; i >= 0; --i) {
      var subdir = this.subdirs_[i];
      if (subdir.Subdirs.Count == 0 && subdir.FileBundles.Count == 0) {
        this.subdirs_.RemoveAt(i);
      }
    }

    this.virtualSubdirsByName_ = null;

    if (this.subdirs_.Count > 1) {
      this.subdirs_.Sort((lhs, rhs) =>
                             StringUtil.NaturalSortInstance.Compare(
                                 lhs.Name,
                                 rhs.Name));
    }

    if (this.fileBundles_.Count > 1) {
      this.fileBundles_.Sort();
    }
  }
}