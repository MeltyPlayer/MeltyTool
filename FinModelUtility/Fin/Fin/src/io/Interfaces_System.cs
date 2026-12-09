using readOnly;

namespace fin.io;

using GMSysIoObj =
    IReadOnlyTreeIoObject<ISystemIoObject, ISystemDirectory, ISystemFile,
        string>;
using GMSysDir =
    IReadOnlyTreeDirectory<ISystemIoObject, ISystemDirectory, ISystemFile,
        string>;
using GMSysFile =
    IReadOnlyTreeFile<ISystemIoObject, ISystemDirectory, ISystemFile, string>;
using System;
using fin.util.types;

[UnionCandidate]
[GenerateReadOnly]
public partial interface ISystemIoObject : ITreeIoObject, GMSysIoObj {
  bool Exists { get; }

  [Const]
  ReadOnlySpan<char> GetParentFullPath();
}

[GenerateReadOnly]
public partial interface ISystemDirectory
    : ISystemIoObject, ITreeDirectory, GMSysDir {
  bool Create();

  bool Delete(bool recursive = false);
  bool DeleteContents();

  void MoveTo(string path);

  ISystemDirectory GetOrCreateSubdir(ReadOnlySpan<char> relativePath);
}

[GenerateReadOnly]
public partial interface ISystemFile : ISystemIoObject, ITreeFile, GMSysFile, IStandaloneFile {
  bool Delete();

  [Const]
  ISystemFile CloneWithFileType(string newFileType);
}