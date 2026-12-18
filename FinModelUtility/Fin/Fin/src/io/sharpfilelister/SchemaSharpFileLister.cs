using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.IO.Abstractions;

using fin.io.filesystem;

using schema.binary;
using schema.binary.attributes;

using static fin.io.sharpfilelister.Interop2;

namespace fin.io.sharpDirLister;

[BinarySchema]
public sealed partial class SchemaDirectoryInformation : IBinaryConvertible {
  [StringEncoding(TextEncoding.Utf8)]
  [CharCount<short>]
  public string Name { get; set; }

  [ElementCount<short>]
  public Uint16SizedString[] FileNames { get; set; } = [];

  [ElementCount<short>]
  public SchemaDirectoryInformation[] Subdirs { get; set; } = [];
}

[BinarySchema]
public sealed partial class Uint16SizedString : IBinaryConvertible {
  [StringEncoding(TextEncoding.Utf8)]
  [CharCount<ushort>]
  public string Name { get; set; }
}

public sealed class SchemaSharpFileLister {
  public const IntPtr INVALID_HANDLE_VALUE = -1;

  //Code based heavily on https://stackoverflow.com/q/47471744
  public static SchemaDirectoryInformation FindNextFilePInvoke(
      string path,
      string name)
    => FindNextFilePInvokeWithSize(path, name).Root;

  public static unsafe (SchemaDirectoryInformation Root, long TotalSize)
      FindNextFilePInvokeWithSize(string path, string name) {
    if (!OperatingSystem.IsWindows() ||
        FinFileSystem.FileSystem is not ComplexFileSystem) {
      return FindViaFileSystem_(
          FinFileSystem.FileSystem.DirectoryInfo.New(path),
          name);
    }

    var pathBuffer = RentPathBuffer(path);
    try {
      WIN32_FIND_DATAW findData = default;
      var totalSize = 0L;
      var root = FindNextFilePInvoke_(
          ref pathBuffer,
          path.Length,
          name,
          ref totalSize,
          &findData);
      return (root, totalSize);
    } finally {
      ArrayPool<char>.Shared.Return(pathBuffer);
    }
  }

  private static (SchemaDirectoryInformation Root, long TotalSize)
      FindViaFileSystem_(IDirectoryInfo dir, string name) {
    var directoryInfo = new SchemaDirectoryInformation { Name = name };
    if (!dir.Exists) {
      return (directoryInfo, 0);
    }

    var fileList = new List<Uint16SizedString>();
    var totalSize = 0L;
    foreach (var file in dir.GetFiles()) {
      fileList.Add(new Uint16SizedString { Name = file.Name });
      totalSize += file.Length;
    }

    var directoryList = new List<SchemaDirectoryInformation>();
    foreach (var subdir in dir.GetDirectories()) {
      if ((subdir.Attributes & FileAttributes.ReparsePoint) != 0) {
        continue;
      }

      var (subInfo, subSize) = FindViaFileSystem_(subdir, subdir.Name);
      directoryList.Add(subInfo);
      totalSize += subSize;
    }

    directoryInfo.FileNames = fileList.ToArray();
    directoryInfo.Subdirs = directoryList.ToArray();
    return (directoryInfo, totalSize);
  }

  //Code based heavily on https://stackoverflow.com/q/47471744
  private static unsafe SchemaDirectoryInformation FindNextFilePInvoke_(
      ref char[] pathBuffer,
      int parentLength,
      string name,
      ref long totalSize,
      WIN32_FIND_DATAW* findDataPtr) {
    var directoryInfo = new SchemaDirectoryInformation { Name = name };
    var fileList = new List<Uint16SizedString>();
    var directoryList = new List<SchemaDirectoryInformation>();

    IntPtr fileSearchHandle = INVALID_HANDLE_VALUE;
    try {
      EnsurePathBufferCapacity(ref pathBuffer, parentLength + 3);
      pathBuffer[parentLength] = '\\';
      pathBuffer[parentLength + 1] = '*';
      pathBuffer[parentLength + 2] = '\0';

      fixed (char* pathPtr = pathBuffer) {
        fileSearchHandle = FindFirstFileExW(
            pathPtr,
            FIND_EX_INFO_BASIC,
            findDataPtr,
            FIND_EX_SEARCH_NAME_MATCH,
            0,
            FIND_FIRST_EX_FLAGS);
      }

      if (fileSearchHandle != INVALID_HANDLE_VALUE) {
        do {
          var fileNameSpan = findDataPtr->FileName;
          if (fileNameSpan is "." or "..") {
            continue;
          }

          var fileName = fileNameSpan.ToString();
          var attributes = findDataPtr->dwFileAttributes;
          if ((attributes & FileAttributes.Directory) == 0) {
            fileList.Add(new Uint16SizedString { Name = fileName });
            totalSize += findDataPtr->FileSize;
          } else if ((attributes & FileAttributes.ReparsePoint) == 0) {
            var subDirLength = fileNameSpan.Length;
            EnsurePathBufferCapacity(
                ref pathBuffer,
                parentLength + 1 + subDirLength + 3);
            pathBuffer[parentLength] = '\\';
            fileNameSpan.CopyTo(pathBuffer.AsSpan(parentLength + 1));
            directoryList.Add(
                FindNextFilePInvoke_(
                    ref pathBuffer,
                    parentLength + 1 + subDirLength,
                    fileName,
                    ref totalSize,
                    findDataPtr));
          }
        } while (FindNextFile(fileSearchHandle, findDataPtr));
      }
    } finally {
      if (fileSearchHandle != INVALID_HANDLE_VALUE) {
        FindClose(fileSearchHandle);
      }
    }

    directoryInfo.FileNames = fileList.ToArray();
    directoryInfo.Subdirs = directoryList.ToArray();

    return directoryInfo;
  }
}