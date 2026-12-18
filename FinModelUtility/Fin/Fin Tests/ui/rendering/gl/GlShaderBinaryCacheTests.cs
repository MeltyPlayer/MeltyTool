using System;
using System.Collections.Generic;
using System.IO;

using NUnit.Framework;

using Assert = NUnit.Framework.Assert;
using CollectionAssert = NUnit.Framework.CollectionAssert;

namespace fin.ui.rendering.gl;

[NonParallelizable]
public sealed class GlShaderBinaryCacheTests {
  private string tempDir_ = null!;

  [SetUp]
  public void SetUp() {
    this.tempDir_ = Path.Join(
        Path.GetTempPath(),
        "fin_shader_cache_tests",
        Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(this.tempDir_);
    GlShaderBinaryCache.SetCacheDirectoryProvider(null);
  }

  [TearDown]
  public void TearDown() {
    GlShaderBinaryCache.SetCacheDirectoryProvider(null);
    if (Directory.Exists(this.tempDir_)) {
      Directory.Delete(this.tempDir_, recursive: true);
    }
  }

  [Test]
  public void TestWriteAndReadValidatedCacheFile() {
    var supported = new HashSet<int> { 0x8E21 };
    var binary = new byte[] { 1, 2, 3, 4, 5, 6 };

    var (vHash, fHash, cachePath) = GlShaderBinaryCache.GetCachePath(
        this.tempDir_,
        "driver_a",
        "void main() {}",
        "out vec4 c; void main() { c = vec4(1); }");

    GlShaderBinaryCache.WriteCacheFile(
        cachePath,
        vHash,
        fHash,
        "NVIDIA|RTX|4.6 NVIDIA 560|gl",
        0x8E21,
        binary);

    Assert.IsTrue(File.Exists(cachePath));

    var loaded = GlShaderBinaryCache.TryReadValidatedCacheFile(
        cachePath,
        vHash,
        fHash,
        "NVIDIA|RTX|4.6 NVIDIA 560|gl",
        supported);
    Assert.IsNotNull(loaded);
    Assert.AreEqual(0x8E21, loaded!.BinaryFormat);
    CollectionAssert.AreEqual(binary, loaded.ProgramBinary);
  }

  [Test]
  public void TestRejectsAndDeletesMismatchedDriverOrFormatOrCorruptFile() {
    var supported = new HashSet<int> { 0x8E21 };
    var binary = new byte[] { 9, 8, 7 };
    var (vHash, fHash, cachePath) = GlShaderBinaryCache.GetCachePath(
        this.tempDir_,
        "driver_a",
        "vs",
        "fs");

    // Wrong driver signature -> rejected and deleted.
    GlShaderBinaryCache.WriteCacheFile(
        cachePath, vHash, fHash, "OLD_DRIVER", 0x8E21, binary);
    Assert.IsNull(GlShaderBinaryCache.TryReadValidatedCacheFile(
                      cachePath, vHash, fHash, "NEW_DRIVER", supported));
    Assert.IsFalse(File.Exists(cachePath));

    // Unsupported binary format -> rejected and deleted.
    GlShaderBinaryCache.WriteCacheFile(
        cachePath, vHash, fHash, "NEW_DRIVER", 0xDEAD, binary);
    Assert.IsNull(GlShaderBinaryCache.TryReadValidatedCacheFile(
                      cachePath, vHash, fHash, "NEW_DRIVER", supported));
    Assert.IsFalse(File.Exists(cachePath));

    // Corrupt file -> rejected and deleted.
    Directory.CreateDirectory(Path.GetDirectoryName(cachePath)!);
    File.WriteAllBytes(cachePath, [0x01, 0x02]);
    Assert.IsNull(GlShaderBinaryCache.TryReadValidatedCacheFile(
                      cachePath, vHash, fHash, "NEW_DRIVER", supported));
    Assert.IsFalse(File.Exists(cachePath));
  }

  [Test]
  public void TestPruneOldCachesRemovesOldDriverFoldersAndLruEntries() {
    var oldDriverDir = Path.Join(this.tempDir_, "old_driver");
    Directory.CreateDirectory(oldDriverDir);
    File.WriteAllBytes(Path.Join(oldDriverDir, "abc.fshb"), [1, 2, 3]);

    var activeDir = Path.Join(this.tempDir_, "active_driver");
    Directory.CreateDirectory(activeDir);

    var now = new DateTime(2026, 12, 18, 12, 0, 0, DateTimeKind.Utc);
    var expiredFile = Path.Join(activeDir, "expired.fshb");
    var olderLruFile = Path.Join(activeDir, "older.fshb");
    var newerLruFile = Path.Join(activeDir, "newer.fshb");

    File.WriteAllBytes(expiredFile, new byte[10]);
    File.SetLastWriteTimeUtc(expiredFile, now.AddDays(-31));

    File.WriteAllBytes(olderLruFile, new byte[100]);
    File.SetLastWriteTimeUtc(olderLruFile, now.AddDays(-5));

    File.WriteAllBytes(newerLruFile, new byte[100]);
    File.SetLastWriteTimeUtc(newerLruFile, now.AddDays(-1));

    // Max 150 bytes: expired (31d > 30d) removed, then older (100+100 > 150) removed.
    GlShaderBinaryCache.PruneOldCaches(
        this.tempDir_,
        "active_driver",
        maxAge: TimeSpan.FromDays(30),
        maxTotalBytes: 150,
        utcNowOverride: now);

    Assert.IsFalse(Directory.Exists(oldDriverDir));
    Assert.IsFalse(File.Exists(expiredFile));
    Assert.IsFalse(File.Exists(olderLruFile));
    Assert.IsTrue(File.Exists(newerLruFile));
  }
}

