using System;
using System.Drawing;
using System.IO;
using System.IO.Hashing;
using System.Threading;

using fin.image.io.dxt;
using fin.image.util;

namespace fin.image.formats;

/// <summary>
///   Stores standard PC S3TC (DXT1, DXT1A, DXT3, DXT5) blocks without
///   eagerly decompressing on the CPU. OpenGL uploads compressed blocks
///   directly when EXT_texture_compression_s3tc is available; CPU pixel
///   consumers lazily decode on demand using <see cref="DxtDecoder" />.
/// </summary>
public sealed class DxtCompressedImage : IImage {
  private readonly byte[] compressedBytes_;
  private Rgba32Image? decodedCache_;
  private TransparencyType? transparencyType_;
  private int? cachedHash_;
  private readonly Lock decodeLock_ = new();
  private bool isDisposed_;

  public DxtCompressedImage(
      PixelFormat pixelFormat,
      int width,
      int height,
      byte[] compressedBytes) {
    if (pixelFormat is not (PixelFormat.DXT1 or PixelFormat.DXT1A
        or PixelFormat.DXT3 or PixelFormat.DXT5)) {
      throw new ArgumentOutOfRangeException(
          nameof(pixelFormat),
          pixelFormat,
          "Only DXT1, DXT1A, DXT3, and DXT5 are supported.");
    }

    this.PixelFormat = pixelFormat;
    this.Width = width;
    this.Height = height;
    this.compressedBytes_ = compressedBytes;
  }

  ~DxtCompressedImage() => this.ReleaseUnmanagedResources_();

  public void Dispose() {
    this.ReleaseUnmanagedResources_();
    GC.SuppressFinalize(this);
  }

  private void ReleaseUnmanagedResources_() {
    if (this.isDisposed_) {
      return;
    }

    this.isDisposed_ = true;
    this.decodedCache_?.Dispose();
    this.decodedCache_ = null;
  }

  public PixelFormat PixelFormat { get; }
  public int Width { get; }
  public int Height { get; }

  public bool HasAlphaChannel => this.PixelFormat != PixelFormat.DXT1;

  public ReadOnlySpan<byte> CompressedBytes => this.compressedBytes_;

  public Rgba32Image AsRgba32Image() {
    if (this.decodedCache_ != null) {
      return this.decodedCache_;
    }

    lock (this.decodeLock_) {
      return this.decodedCache_ ??= DxtDecoder.Decode(
          this.PixelFormat,
          this.compressedBytes_,
          this.Width,
          this.Height);
    }
  }

  public TransparencyType GetTransparencyType()
    => this.transparencyType_ ??=
        TransparencyTypeUtil.GetDxtTransparencyType(
            this.PixelFormat,
            this.compressedBytes_,
            this.Width,
            this.Height);

  public void Access(IImage.AccessHandler accessHandler)
    => this.AsRgba32Image().Access(accessHandler);

  public Bitmap AsBitmap() => this.AsRgba32Image().AsBitmap();

  public void ExportToStream(Stream stream, LocalImageFormat imageFormat)
    => this.AsRgba32Image().ExportToStream(stream, imageFormat);

  public override bool Equals(object? obj)
    => ReferenceEquals(this, obj) ||
       (obj is IReadOnlyImage other && this.Equals(other));

  public bool Equals(IReadOnlyImage? other) {
    if (other == null) {
      return false;
    }

    if (ReferenceEquals(this, other)) {
      return true;
    }

    if (this.Width != other.Width || this.Height != other.Height) {
      return false;
    }

    if (other is DxtCompressedImage otherDxt &&
        this.PixelFormat == otherDxt.PixelFormat) {
      return this.compressedBytes_.AsSpan()
                 .SequenceEqual(otherDxt.compressedBytes_);
    }

    return this.AsRgba32Image().Equals(other);
  }

  public override int GetHashCode() {
    if (this.cachedHash_ != null) {
      return this.cachedHash_.Value;
    }

    var crc = new Crc32();
    crc.Append([(byte) this.PixelFormat]);
    crc.Append(this.compressedBytes_);
    var hash = (int) crc.GetCurrentHashAsUInt32();
    this.cachedHash_ = hash;
    return hash;
  }
}
