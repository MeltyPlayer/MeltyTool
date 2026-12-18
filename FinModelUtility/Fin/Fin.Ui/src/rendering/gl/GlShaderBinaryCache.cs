using System;
using System.Buffers;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.Hashing;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using OpenTK.Graphics.OpenGL4;

using schema.binary;

namespace fin.ui.rendering.gl;

/// <summary>
///   Persistent on-disk cache for linked OpenGL program binaries keyed by
///   shader source hashes and partitioned by GPU/driver signature.
/// </summary>
public static class GlShaderBinaryCache {
  private const long DEFAULT_MAX_CACHE_BYTES_ = 64L * 1024 * 1024;
  private static readonly TimeSpan DEFAULT_MAX_AGE_ = TimeSpan.FromDays(30);
  private static readonly TimeSpan TOUCH_THROTTLE_ = TimeSpan.FromHours(24);

  private static readonly Lock CONFIG_LOCK_ = new();
  private static Func<string?>? cacheDirectoryProvider_;
  private static string? resolvedCacheDirectory_;
  private static bool cacheDirectoryResolved_;
  private static string? prunedDriverKey_;

  private static readonly ConcurrentDictionary<string, byte>
      SESSION_ACTIVE_PATHS_ = new(StringComparer.OrdinalIgnoreCase);

  public static void SetCacheDirectoryProvider(Func<string?>? provider) {
    lock (CONFIG_LOCK_) {
      cacheDirectoryProvider_ = provider;
      resolvedCacheDirectory_ = null;
      cacheDirectoryResolved_ = false;
      prunedDriverKey_ = null;
    }
    SESSION_ACTIVE_PATHS_.Clear();
  }

  public static void Initialize(string? cacheDirectory)
    => SetCacheDirectoryProvider(
        cacheDirectory == null ? null : () => cacheDirectory);

  public static string? CacheRootDirectory {
    get {
      lock (CONFIG_LOCK_) {
        if (!cacheDirectoryResolved_) {
          cacheDirectoryResolved_ = true;
          try {
            resolvedCacheDirectory_ = cacheDirectoryProvider_?.Invoke();
          } catch {
            resolvedCacheDirectory_ = null;
          }
        }

        return resolvedCacheDirectory_;
      }
    }
  }

  public static bool IsEnabled
    => OpenGlFeatureService.SupportsProgramBinary &&
       !string.IsNullOrEmpty(OpenGlFeatureService.DriverKey) &&
       !string.IsNullOrEmpty(CacheRootDirectory);

  public static bool TryLoadProgram(
      string vertexSrc,
      string fragmentSrc,
      out int programId) {
    programId = 0;
    if (!IsEnabled) {
      return false;
    }

    var cacheRoot = CacheRootDirectory!;
    var driverKey = OpenGlFeatureService.DriverKey;
    var driverSignature = OpenGlFeatureService.DriverSignature;
    var (vertexHash, fragmentHash, cachePath) =
        GetCachePath(cacheRoot, driverKey, vertexSrc, fragmentSrc);

    var cacheFile = TryReadValidatedCacheFile(
        cachePath,
        vertexHash,
        fragmentHash,
        driverSignature,
        OpenGlFeatureService.SupportedProgramBinaryFormats);
    if (cacheFile == null) {
      return false;
    }

    var pid = GL.CreateProgram();
    if (pid == 0) {
      return false;
    }

    GL.ProgramBinary(
        pid,
        (BinaryFormat) cacheFile.BinaryFormat,
        cacheFile.ProgramBinary,
        cacheFile.ProgramBinary.Length);

    GL.GetProgram(pid, GetProgramParameterName.LinkStatus, out var linkStatus);
    if (linkStatus == 0) {
      GL.DeleteProgram(pid);
      TryDeleteFile_(cachePath);
      return false;
    }

    programId = pid;
    return true;
  }

  public static void TrySaveProgram(
      int programId,
      string vertexSrc,
      string fragmentSrc) {
    if (!IsEnabled) {
      return;
    }

    GL.GetProgram(
        programId,
        GetProgramParameterName.ProgramBinaryLength,
        out var binaryLength);
    if (binaryLength <= 0) {
      return;
    }

    var binary = new byte[binaryLength];
    GL.GetProgramBinary(
        programId,
        binaryLength,
        out var actualLength,
        out var binaryFormat,
        binary);
    var formatInt = (int) binaryFormat;
    if (actualLength <= 0 ||
        actualLength > binary.Length ||
        !OpenGlFeatureService.SupportedProgramBinaryFormats.Contains(
            formatInt)) {
      return;
    }

    if (actualLength < binary.Length) {
      Array.Resize(ref binary, actualLength);
    }

    var cacheRoot = CacheRootDirectory!;
    var driverKey = OpenGlFeatureService.DriverKey;
    var driverSignature = OpenGlFeatureService.DriverSignature;
    var (vertexHash, fragmentHash, cachePath) =
        GetCachePath(cacheRoot, driverKey, vertexSrc, fragmentSrc);

    SESSION_ACTIVE_PATHS_[cachePath] = 0;
    _ = Task.Run(() => WriteCacheFile(
                     cachePath,
                     vertexHash,
                     fragmentHash,
                     driverSignature,
                     formatInt,
                     binary));
  }

  public static void ScheduleBackgroundPrune() {
    if (!IsEnabled) {
      return;
    }

    var cacheRoot = CacheRootDirectory!;
    var driverKey = OpenGlFeatureService.DriverKey;

    lock (CONFIG_LOCK_) {
      if (prunedDriverKey_ == driverKey) {
        return;
      }
      prunedDriverKey_ = driverKey;
    }

    _ = Task.Run(() => PruneOldCaches(cacheRoot, driverKey));
  }

  public static (UInt128 VertexHash, UInt128 FragmentHash, string CachePath)
      GetCachePath(
          string cacheRoot,
          string driverKey,
          string vertexSrc,
          string fragmentSrc) {
    var vertexHash = ComputeXxHash128_(vertexSrc);
    var fragmentHash = ComputeXxHash128_(fragmentSrc);

    Span<byte> combined = stackalloc byte[32];
    MemoryMarshal.Write(combined[..16], in vertexHash);
    MemoryMarshal.Write(combined[16..], in fragmentHash);
    var fileHash = Convert.ToHexStringLower(XxHash128.Hash(combined));

    var cachePath = Path.Join(cacheRoot, driverKey, $"{fileHash}.fshb");
    return (vertexHash, fragmentHash, cachePath);
  }

  public static GlShaderBinaryCacheFile? TryReadValidatedCacheFile(
      string cachePath,
      UInt128 vertexHash,
      UInt128 fragmentHash,
      string expectedDriverSignature,
      IReadOnlySet<int> supportedBinaryFormats) {
    if (!File.Exists(cachePath)) {
      return null;
    }

    GlShaderBinaryCacheFile cacheFile;
    try {
      using var stream = File.OpenRead(cachePath);
      using var br = new SchemaBinaryReader(stream, Endianness.LittleEndian);
      cacheFile = br.ReadNew<GlShaderBinaryCacheFile>();
    } catch {
      TryDeleteFile_(cachePath);
      return null;
    }

    if (cacheFile.Magic != GlShaderBinaryCacheFile.EXPECTED_MAGIC ||
        cacheFile.CacheFormatVersion !=
        GlShaderBinaryCacheFile.CURRENT_CACHE_FORMAT_VERSION ||
        cacheFile.ShaderGeneratorVersion !=
        GlShaderBinaryCacheFile.CURRENT_SHADER_GENERATOR_VERSION ||
        cacheFile.VertexHashLo != (ulong) vertexHash ||
        cacheFile.VertexHashHi != (ulong) (vertexHash >> 64) ||
        cacheFile.FragmentHashLo != (ulong) fragmentHash ||
        cacheFile.FragmentHashHi != (ulong) (fragmentHash >> 64) ||
        cacheFile.DriverSignature != expectedDriverSignature ||
        cacheFile.ProgramBinary.Length == 0 ||
        !supportedBinaryFormats.Contains(cacheFile.BinaryFormat)) {
      TryDeleteFile_(cachePath);
      return null;
    }

    TryTouchThrottled_(cachePath);
    return cacheFile;
  }

  public static void WriteCacheFile(
      string cachePath,
      UInt128 vertexHash,
      UInt128 fragmentHash,
      string driverSignature,
      int binaryFormat,
      byte[] binary) {
    var directory = Path.GetDirectoryName(cachePath);
    if (string.IsNullOrEmpty(directory)) {
      return;
    }

    var tempPath = $"{cachePath}.{Guid.NewGuid():N}.tmp";
    try {
      Directory.CreateDirectory(directory);

      var cacheFile = new GlShaderBinaryCacheFile {
          VertexHashLo = (ulong) vertexHash,
          VertexHashHi = (ulong) (vertexHash >> 64),
          FragmentHashLo = (ulong) fragmentHash,
          FragmentHashHi = (ulong) (fragmentHash >> 64),
          DriverSignature = driverSignature,
          BinaryFormat = binaryFormat,
          ProgramBinary = binary,
      };

      var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
      cacheFile.Write(bw);
      using (var stream = File.Create(tempPath)) {
        bw.CompleteAndCopyTo(stream);
      }

      File.Move(tempPath, cachePath, overwrite: true);
      SESSION_ACTIVE_PATHS_[cachePath] = 0;
    } catch {
      TryDeleteFile_(tempPath);
    }
  }

  public static void PruneOldCaches(
      string cacheRootDirectory,
      string activeDriverKey,
      TimeSpan? maxAge = null,
      long maxTotalBytes = DEFAULT_MAX_CACHE_BYTES_,
      DateTime? utcNowOverride = null) {
    if (!Directory.Exists(cacheRootDirectory)) {
      return;
    }

    var now = utcNowOverride ?? DateTime.UtcNow;
    var ageLimit = maxAge ?? DEFAULT_MAX_AGE_;

    // Remove stale caches produced by earlier GPU models or driver versions.
    try {
      foreach (var dir in Directory.EnumerateDirectories(cacheRootDirectory)) {
        var dirName = Path.GetFileName(dir);
        if (!string.Equals(
                dirName,
                activeDriverKey,
                StringComparison.OrdinalIgnoreCase)) {
          try {
            Directory.Delete(dir, recursive: true);
          } catch {
            // Ignore locked files in other processes.
          }
        }
      }
    } catch {
      // Ignore enumeration errors.
    }

    var activeDir = Path.Join(cacheRootDirectory, activeDriverKey);
    if (!Directory.Exists(activeDir)) {
      return;
    }

    try {
      foreach (var tmpFile in Directory.EnumerateFiles(activeDir, "*.tmp")) {
        try {
          if (now - File.GetLastWriteTimeUtc(tmpFile) > TimeSpan.FromHours(1)) {
            File.Delete(tmpFile);
          }
        } catch {
          // Ignore locked temp files.
        }
      }

      var entries = new List<(string path, long size, DateTime lastWriteUtc)>();
      long totalBytes = 0;

      foreach (var file in Directory.EnumerateFiles(activeDir, "*.fshb")) {
        try {
          var info = new FileInfo(file);
          var lastWrite = info.LastWriteTimeUtc;
          if (!SESSION_ACTIVE_PATHS_.ContainsKey(file) &&
              now - lastWrite > ageLimit) {
            info.Delete();
            continue;
          }

          var len = info.Length;
          totalBytes += len;
          entries.Add((file, len, lastWrite));
        } catch {
          // Ignore locked/missing files.
        }
      }

      if (totalBytes <= maxTotalBytes) {
        return;
      }

      entries.Sort(static (lhs, rhs)
                       => lhs.lastWriteUtc.CompareTo(rhs.lastWriteUtc));
      foreach (var (path, size, _) in entries) {
        if (totalBytes <= maxTotalBytes) {
          break;
        }
        if (SESSION_ACTIVE_PATHS_.ContainsKey(path)) {
          continue;
        }

        if (TryDeleteFile_(path)) {
          totalBytes -= size;
        }
      }
    } catch {
      // Ignore enumeration errors.
    }
  }

  private static UInt128 ComputeXxHash128_(string value) {
    var byteCount = Encoding.UTF8.GetByteCount(value);
    if (byteCount <= 1024) {
      Span<byte> buf = stackalloc byte[byteCount];
      Encoding.UTF8.GetBytes(value, buf);
      return XxHash128.HashToUInt128(buf);
    }

    var rented = ArrayPool<byte>.Shared.Rent(byteCount);
    try {
      var written = Encoding.UTF8.GetBytes(value, rented);
      return XxHash128.HashToUInt128(rented.AsSpan(0, written));
    } finally {
      ArrayPool<byte>.Shared.Return(rented);
    }
  }

  private static void TryTouchThrottled_(string cachePath) {
    if (!SESSION_ACTIVE_PATHS_.TryAdd(cachePath, 0)) {
      return;
    }

    try {
      var now = DateTime.UtcNow;
      if (now - File.GetLastWriteTimeUtc(cachePath) > TOUCH_THROTTLE_) {
        File.SetLastWriteTimeUtc(cachePath, now);
      }
    } catch {
      // Best-effort LRU touch only.
    }
  }

  private static bool TryDeleteFile_(string path) {
    try {
      if (File.Exists(path)) {
        File.Delete(path);
      }
      return true;
    } catch {
      return false;
    }
  }
}

