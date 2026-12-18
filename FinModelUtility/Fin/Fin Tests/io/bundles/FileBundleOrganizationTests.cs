using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

using fin.util.progress;

using NUnit.Framework;

namespace fin.io.bundles;

public sealed class FileBundleOrganizationTests {
  private sealed record TestFileBundle(
      IReadOnlyTreeFile MainFile,
      string? VirtualDirectoryPath = null) : IFileBundle {
    public FileBundleType Type => default;
  }

  [Test]
  public void TestFileBundleDirectoryGetOrAddSubdirAndCleanUp() {
    var tempDir = Directory.CreateTempSubdirectory("fin_dir_test_");
    try {
      var filePath = Path.Combine(tempDir.FullName, "dummy.bin");
      File.WriteAllText(filePath, "x");
      var hierarchy = FileHierarchy.From(new FinDirectory(tempDir.FullName));
      var file = hierarchy.Root.GetExistingFiles().Single();

      var root = new FileBundleDirectory("(root)");

      var addedFirst = root.AddSubdir("alpha");
      var gotFirst = root.GetOrAddSubdir("alpha");
      Assert.That(gotFirst, Is.SameAs(addedFirst));

      var v2 = root.GetOrAddSubdir("sub2");
      var v2Again = root.GetOrAddSubdir("sub2");
      var v10 = root.GetOrAddSubdir("sub10");
      var empty = root.GetOrAddSubdir("empty");

      Assert.That(v2Again, Is.SameAs(v2));
      Assert.That(v2, Is.Not.SameAs(v10));
      Assert.That(empty, Is.Not.SameAs(v2));

      v10.AddFileBundle(new TestFileBundle(file));
      v2.AddFileBundle(new TestFileBundle(file));

      root.CleanUp();

      Assert.That(
          root.Subdirs.Select(d => d.Name).ToArray(),
          Is.EqualTo(new[] { "sub2", "sub10" }));
    } finally {
      tempDir.Delete(recursive: true);
    }
  }

  [Test]
  public void TestFileBundleTreeOrganizerRealVirtualAndParallelCleanup() {
    var tempDir = Directory.CreateTempSubdirectory("fin_tree_test_");
    try {
      for (var i = 1; i <= 10; ++i) {
        var dir = Directory.CreateDirectory(
            Path.Combine(tempDir.FullName, $"game{i}"));
        File.WriteAllText(Path.Combine(dir.FullName, $"a{i}.bin"), "x");
      }

      var realSub = Directory.CreateDirectory(
          Path.Combine(tempDir.FullName, "shared", "realSub"));
      File.WriteAllText(Path.Combine(realSub.FullName, "root.bin"), "x");

      var hierarchy = FileHierarchy.From(new FinDirectory(tempDir.FullName));
      var organizer = new FileBundleTreeOrganizer();

      for (var i = 1; i <= 10; ++i) {
        var subdir = hierarchy.Root.AssertGetExistingSubdir($"game{i}");
        var file = subdir.GetExistingFiles().Single();
        organizer.Add(new TestFileBundle(file));
      }

      var sharedFile = hierarchy.Root.AssertGetExistingSubdir("shared/realSub")
                                .GetExistingFiles()
                                .Single();
      organizer.Add(new TestFileBundle(sharedFile, "shared/realSub/v10"));
      organizer.Add(new TestFileBundle(sharedFile, "shared/realSub/v2"));
      organizer.Add(new TestFileBundle(sharedFile, "shared/realSub/v2"));

      var cleanedRoot = organizer.CleanUpAndGetRoot();
      var testFolderNode = TraverseToFolder(cleanedRoot, tempDir.Name);
      Assert.That(testFolderNode, Is.Not.Null);

      var expectedNames = new[] {
          "game1", "game2", "game3", "game4", "game5",
          "game6", "game7", "game8", "game9", "game10",
          "shared",
      };
      Assert.That(
          testFolderNode!.Subdirs.Select(d => d.Name).ToArray(),
          Is.EqualTo(expectedNames));

      var realSubNode = testFolderNode.Subdirs
                                      .Single(d => d.Name == "shared")
                                      .Subdirs
                                      .Single(d => d.Name == "realSub");
      Assert.That(
          realSubNode.Subdirs.Select(d => d.Name).ToArray(),
          Is.EqualTo(new[] { "v2", "v10" }));
      Assert.That(realSubNode.Subdirs[0].FileBundles.Count, Is.EqualTo(2));
      Assert.That(realSubNode.Subdirs[1].FileBundles.Count, Is.EqualTo(1));
    } finally {
      tempDir.Delete(recursive: true);
    }
  }

  [Test]
  public void TestParallelFileBundleGathererAccumulatorFlushesBeforeCompletion() {
    var tempDir = Directory.CreateTempSubdirectory("fin_gather_test_");
    try {
      var filePath = Path.Combine(tempDir.FullName, "dummy.bin");
      File.WriteAllText(filePath, "x");
      var hierarchy = FileHierarchy.From(new FinDirectory(tempDir.FullName));
      var file = hierarchy.Root.GetExistingFiles().Single();

      var accumulator = new ParallelFileBundleGathererAccumulator();
      const int gathererCount = 16;
      const int bundlesPerGatherer = 3;

      for (var i = 0; i < gathererCount; ++i) {
        var gathererIndex = i;
        accumulator.Add((org, progress) => {
          if (gathererIndex == 0) {
            Thread.Sleep(15);
          }

          progress.ReportProgress(0.5f);
          for (var j = 0; j < bundlesPerGatherer; ++j) {
            org.Add(new TestFileBundle(file, $"g{gathererIndex}/b{j}"));
          }
        });
      }

      var organizer = new FileBundleListOrganizer();
      var progress = new PercentageProgress();
      var countAtCompletion = -1;
      var completionCount = 0;
      progress.OnComplete += (_, _) => {
        completionCount++;
        countAtCompletion = organizer.List.Count;
      };

      accumulator.GatherFileBundles(organizer, progress);

      Assert.That(completionCount, Is.EqualTo(1));
      Assert.That(countAtCompletion,
                  Is.EqualTo(gathererCount * bundlesPerGatherer));
      Assert.That(organizer.List.Count,
                  Is.EqualTo(gathererCount * bundlesPerGatherer));
    } finally {
      tempDir.Delete(recursive: true);
    }
  }

  [Test]
  public void TestParallelFileBundleGathererAccumulatorEmptyCompletes() {
    var accumulator = new ParallelFileBundleGathererAccumulator();
    var organizer = new FileBundleListOrganizer();
    var progress = new PercentageProgress();
    var completed = false;
    progress.OnComplete += (_, _) => completed = true;

    accumulator.GatherFileBundles(organizer, progress);

    Assert.That(completed, Is.True);
    Assert.That(organizer.List.Count, Is.EqualTo(0));
  }

  private static IFileBundleDirectory? TraverseToFolder(
      IFileBundleDirectory dir,
      string targetName) {
    if (dir.Name == targetName) {
      return dir;
    }

    foreach (var subdir in dir.Subdirs) {
      var match = TraverseToFolder(subdir, targetName);
      if (match != null) {
        return match;
      }
    }

    return null;
  }
}

