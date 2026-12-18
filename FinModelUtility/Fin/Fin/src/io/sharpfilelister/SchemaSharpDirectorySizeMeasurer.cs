using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.IO.Abstractions;

using fin.io.filesystem;

using static fin.io.sharpfilelister.Interop2;

namespace fin.io.sharpDirLister;

public sealed class SchemaSharpDirectorySizeMeasurer {
  public const IntPtr INVALID_HANDLE_VALUE = -1;

  public unsafe long MeasureSizeOfDirectory(string fullPath) {
    if (string.IsNullOrEmpty(fullPath)) {
      return 0;
    }

    if (!OperatingSystem.IsWindows() ||
        FinFileSystem.FileSystem is not ComplexFileSystem) {
      return MeasureSizeViaFileSystem_(fullPath);
    }

    var pathBuffer = RentPathBuffer(fullPath);
    try {
      WIN32_FIND_DATAW findData = default;
      var totalSize = 0L;
      FindNextFilePInvoke_(
          ref pathBuffer,
          fullPath.Length,
          ref totalSize,
          ref findData,
          &findData);
      return totalSize;
    } finally {
      ArrayPool<char>.Shared.Return(pathBuffer);
    }
  }

  private static long MeasureSizeViaFileSystem_(string fullPath) {
    var rootDir = FinFileSystem.FileSystem.DirectoryInfo.New(fullPath);
    if (!rootDir.Exists) {
      return 0;
    }

    var totalSize = 0L;
    var pending = new Stack<IDirectoryInfo>();
    pending.Push(rootDir);

    while (pending.Count > 0) {
      var dir = pending.Pop();
      foreach (var file in dir.EnumerateFiles()) {
        totalSize += file.Length;
      }

      foreach (var subdir in dir.EnumerateDirectories()) {
        if ((subdir.Attributes & FileAttributes.ReparsePoint) == 0) {
          pending.Push(subdir);
        }
      }
    }

    return totalSize;
  }

  //Code based heavily on https://stackoverflow.com/q/47471744
  private static unsafe void FindNextFilePInvoke_(
      ref char[] pathBuffer,
      int parentLength,
      ref long totalSize,
      ref WIN32_FIND_DATAW findData,
      WIN32_FIND_DATAW* findDataPtr) {
    IntPtr fileSearchHandle = INVALID_HANDLE_VALUE;
    try {
      EnsurePathBufferCapacity(ref pathBuffer, parentLength + 3);
      pathBuffer[parentLength] = '\\';
      pathBuffer[parentLength + 1] = '*';
      pathBuffer[parentLength + 2] = '\0';

      fixed (char* pathPtr = pathBuffer) {
        fileSearchHandle = FindFirstFileExW(
            pathPtr,
            // Bypasses MS-DOS short name query
            FIND_EX_INFO_BASIC,
            findDataPtr,
            FIND_EX_SEARCH_NAME_MATCH,
            0,
            // Uses larger kernel buffer size
            FIND_FIRST_EX_FLAGS);
      }

      if (fileSearchHandle != INVALID_HANDLE_VALUE) {
        do {
          var fileName = findData.FileName;
          if (fileName is "." or "..") {
            continue;
          }

          var attributes = findData.dwFileAttributes;
          if ((attributes & FileAttributes.Directory) == 0) {
            totalSize += findData.FileSize;
          } else if ((attributes & FileAttributes.ReparsePoint) == 0) {
            var subDirLength = fileName.Length;
            EnsurePathBufferCapacity(
                ref pathBuffer,
                parentLength + 1 + subDirLength + 3);
            pathBuffer[parentLength] = '\\';
            fileName.CopyTo(pathBuffer.AsSpan(parentLength + 1));
            FindNextFilePInvoke_(ref pathBuffer,
                                 parentLength + 1 + subDirLength,
                                 ref totalSize,
                                 ref findData,
                                 findDataPtr);
          }
        } while (FindNextFile(fileSearchHandle, findDataPtr));
      }
    } finally {
      if (fileSearchHandle != INVALID_HANDLE_VALUE) {
        FindClose(fileSearchHandle);
      }
    }
  }
}