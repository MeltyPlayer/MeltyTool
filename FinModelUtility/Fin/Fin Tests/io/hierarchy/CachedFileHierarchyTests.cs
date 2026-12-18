using System;
using System.IO;
using System.IO.Abstractions.TestingHelpers;
using System.Linq;

using fin.config;
using fin.io.sharpDirLister;

using NUnit.Framework;

namespace fin.io.hierarchy;

public sealed class CachedFileHierarchyTests {
  [Test]
  public void TestSinglePassSizeAndCacheRoundTripAndCorruptRecovery() {
    var tempDir = Directory.CreateTempSubdirectory("fin_cache_test_");
    var prevVerify = FinConfig.VerifyCachedFileHierarchySize;
    try {
      FinConfig.VerifyCachedFileHierarchySize = true;

      var dataDir = Directory.CreateDirectory(
          Path.Combine(tempDir.FullName, "data"));
      var subDir = Directory.CreateDirectory(
          Path.Combine(dataDir.FullName, "sub"));
      File.WriteAllBytes(Path.Combine(dataDir.FullName, "root.bin"),
                         new byte[12]);
      File.WriteAllBytes(Path.Combine(subDir.FullName, "Item.PNG"),
                         new byte[30]);

      var (info, totalSize) = SchemaSharpFileLister.FindNextFilePInvokeWithSize(
          dataDir.FullName,
          "");
      Assert.That(totalSize, Is.EqualTo(42));
      Assert.That(
          new SchemaSharpDirectorySizeMeasurer().MeasureSizeOfDirectory(
              dataDir.FullName),
          Is.EqualTo(42));
      Assert.That(info.FileNames.Select(f => f.Name).ToArray(),
                  Is.EqualTo(new[] { "root.bin" }));
      Assert.That(info.Subdirs.Select(d => d.Name).ToArray(),
                  Is.EqualTo(new[] { "sub" }));

      var cacheFile = new FinFile(Path.Combine(tempDir.FullName, "hierarchy.cache"));
      var first = new CachedFileHierarchy(
          "test_game",
          new FinDirectory(dataDir.FullName),
          cacheFile,
          forceUseCaching: true);
      Assert.That(cacheFile.Exists, Is.True);

      var second = new CachedFileHierarchy(
          "test_game",
          new FinDirectory(dataDir.FullName),
          cacheFile,
          forceUseCaching: true);
      Assert.That(
          second.Root.TryToGetExistingFileWithFileType(
              "sub/Item",
              out var pngFile,
              ".txt",
              ".png"),
          Is.True);
      Assert.That(pngFile.DisplayFullPath, Is.EqualTo("//test_game/sub/Item.PNG"));
      Assert.That(ReferenceEquals(pngFile.DisplayFullPath, pngFile.DisplayFullPath),
                  Is.True);

      Assert.That(
          second.Root.TryToGetExistingFileWithFileType(
              "sub/Item",
              out _,
              ".bin"),
          Is.False);
      Assert.That(
          second.Root.TryToGetExistingFileWithFileType(
              "missing/Item",
              out _,
              ".png"),
          Is.False);

      // Truncate cache file to verify corrupt cache fallback & rebuild
      File.WriteAllBytes(cacheFile.FullPath, [1, 2, 3]);
      var third = new CachedFileHierarchy(
          "test_game",
          new FinDirectory(dataDir.FullName),
          cacheFile,
          forceUseCaching: true);
      Assert.That(third.Root.TryToGetExistingFile("root.bin", out _), Is.True);
      Assert.That(first.Root.AssertGetExistingFile("root.bin").FullPath,
                  Is.EqualTo(third.Root.AssertGetExistingFile("root.bin").FullPath));
    } finally {
      FinConfig.VerifyCachedFileHierarchySize = prevVerify;
      tempDir.Delete(recursive: true);
    }
  }

  [Test]
  [NonParallelizable]
  public void TestNonOsFileSystemFallbackSupportsDeepPaths() {
    var prevFs = FinFileSystem.FileSystem;
    try {
      var mockFs = new MockFileSystem();
      var deepSegment = new string('d', 120);
      var deepDir = $@"C:\root\{deepSegment}\{deepSegment}\{deepSegment}";
      mockFs.AddFile($@"{deepDir}\asset.bin", new MockFileData(new byte[17]));
      mockFs.AddFile(@"C:\root\top.txt", new MockFileData(new byte[5]));
      FinFileSystem.FileSystem = mockFs;

      var (root, totalSize) =
          SchemaSharpFileLister.FindNextFilePInvokeWithSize(@"C:\root", "");
      Assert.That(totalSize, Is.EqualTo(22));
      Assert.That(
          new SchemaSharpDirectorySizeMeasurer().MeasureSizeOfDirectory(@"C:\root"),
          Is.EqualTo(22));
      Assert.That(root.FileNames.Select(f => f.Name).ToArray(),
                  Is.EqualTo(new[] { "top.txt" }));
      Assert.That(
          root.Subdirs[0].Subdirs[0].Subdirs[0].FileNames.Select(f => f.Name)
              .ToArray(),
          Is.EqualTo(new[] { "asset.bin" }));
    } finally {
      FinFileSystem.FileSystem = prevFs;
    }
  }
}

