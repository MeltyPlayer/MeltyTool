using System;
using System.Buffers.Binary;
using System.IO;
using System.Text;

using fin.image.formats;
using fin.image.util;

using NUnit.Framework;

using SixLabors.ImageSharp.PixelFormats;

using Assert = NUnit.Framework.Assert;

namespace fin.image.io.dxt;

public sealed class DxtDecoderTests {
  [Test]
  public void TestDxt3AndDxt5TransparencyMatchesDecodedPixels() {
    const int width = 8;
    const int height = 8;

    // 4 DXT3 blocks (16 bytes each):
    // block 0: all 0xFF alpha; block 1: contains 0x00 alpha -> MASK;
    // block 2: contains 0x80 alpha -> TRANSPARENT.
    var dxt3Opaque = new byte[4 * 16];
    for (var b = 0; b < 4; ++b) {
      BinaryPrimitives.WriteUInt64LittleEndian(
          dxt3Opaque.AsSpan(b * 16),
          ulong.MaxValue);
    }

    AssertDxtTransparencyMatchesDecoded_(
        PixelFormat.DXT3,
        width,
        height,
        dxt3Opaque,
        TransparencyType.OPAQUE);

    var dxt3Mask = (byte[]) dxt3Opaque.Clone();
    dxt3Mask[16] = 0xF0; // alpha nibble 0 at pixel 0 of block 1
    AssertDxtTransparencyMatchesDecoded_(
        PixelFormat.DXT3,
        width,
        height,
        dxt3Mask,
        TransparencyType.MASK);

    var dxt3Trans = (byte[]) dxt3Mask.Clone();
    dxt3Trans[32] = 0xF8; // alpha nibble 8 -> 0x88 -> TRANSPARENT
    AssertDxtTransparencyMatchesDecoded_(
        PixelFormat.DXT3,
        width,
        height,
        dxt3Trans,
        TransparencyType.TRANSPARENT);

    // DXT5 opaque, mask, transparent
    var dxt5Opaque = new byte[4 * 16];
    for (var b = 0; b < 4; ++b) {
      dxt5Opaque[b * 16 + 0] = 255;
      dxt5Opaque[b * 16 + 1] = 255;
    }

    AssertDxtTransparencyMatchesDecoded_(
        PixelFormat.DXT5,
        width,
        height,
        dxt5Opaque,
        TransparencyType.OPAQUE);

    var dxt5Mask = (byte[]) dxt5Opaque.Clone();
    // a0 = 0, a1 = 255, all indices = 0 -> alpha 0 everywhere in block 1
    dxt5Mask[16 + 0] = 0;
    dxt5Mask[16 + 1] = 255;
    AssertDxtTransparencyMatchesDecoded_(
        PixelFormat.DXT5,
        width,
        height,
        dxt5Mask,
        TransparencyType.MASK);

    var dxt5Trans = (byte[]) dxt5Mask.Clone();
    // a0 = 200, a1 = 100, index 2 -> ~186 -> TRANSPARENT
    dxt5Trans[32 + 0] = 200;
    dxt5Trans[32 + 1] = 100;
    dxt5Trans[32 + 2] = 2;
    AssertDxtTransparencyMatchesDecoded_(
        PixelFormat.DXT5,
        width,
        height,
        dxt5Trans,
        TransparencyType.TRANSPARENT);
  }

  [Test]
  public void TestDxt1AndDxt1ATransparencyAndRgbaVectorizedScan() {
    // 8x8 DXT1A: c0=1, c1=2 (transparent mode), idx=0b11 at pixel (0,0)
    var dxt1aBytes = new byte[4 * 8];
    BinaryPrimitives.WriteUInt16LittleEndian(dxt1aBytes.AsSpan(0), 1);
    BinaryPrimitives.WriteUInt16LittleEndian(dxt1aBytes.AsSpan(2), 2);
    BinaryPrimitives.WriteUInt32LittleEndian(dxt1aBytes.AsSpan(4), 0b11u);

    AssertDxtTransparencyMatchesDecoded_(
        PixelFormat.DXT1A,
        8,
        8,
        dxt1aBytes,
        TransparencyType.MASK);

    // Same block as PixelFormat.DXT1 (no alpha): always OPAQUE with A=255
    AssertDxtTransparencyMatchesDecoded_(
        PixelFormat.DXT1,
        8,
        8,
        dxt1aBytes,
        TransparencyType.OPAQUE);

    // Large Rgba32Image >= 8 pixels verifies SIMD Vector256 transparency path
    using var rgba = new Rgba32Image(PixelFormat.RGBA8888, 16, 16);
    using (var l = rgba.Lock()) {
      l.Pixels.Fill(new Rgba32(10, 20, 30, 255));
    }
    Assert.That(TransparencyTypeUtil.GetTransparencyType(rgba),
                Is.EqualTo(TransparencyType.OPAQUE));

    using (var l = rgba.Lock()) {
      l.Pixels[31] = new Rgba32(10, 20, 30, 0);
    }
    Assert.That(TransparencyTypeUtil.GetTransparencyType(rgba),
                Is.EqualTo(TransparencyType.MASK));

    using (var l = rgba.Lock()) {
      l.Pixels[63] = new Rgba32(10, 20, 30, 128);
    }
    Assert.That(TransparencyTypeUtil.GetTransparencyType(rgba),
                Is.EqualTo(TransparencyType.TRANSPARENT));
  }

  [Test]
  public void TestDdsReaderReadsCompressedMipmapsWithoutEagerDecode() {
    var ddsBytes = BuildTestDdsDxt5(8, 8, 4);
    using var ms = new MemoryStream(ddsBytes, writable: false);
    var mipMap = new DdsReader().Read(ms);

    Assert.That(mipMap.Levels.Count, Is.EqualTo(4));
    Assert.That(mipMap.Levels[0].Width, Is.EqualTo(8));
    Assert.That(mipMap.Levels[1].Width, Is.EqualTo(4));
    Assert.That(mipMap.Levels[2].Width, Is.EqualTo(2));
    Assert.That(mipMap.Levels[3].Width, Is.EqualTo(1));

    foreach (var level in mipMap.Levels) {
      Assert.That(level.Impl, Is.InstanceOf<DxtCompressedImage>());
      Assert.That(level.Impl.PixelFormat, Is.EqualTo(PixelFormat.DXT5));
      level.Impl.Dispose();
    }
  }

  [Test]
  public void TestDxt5ParallelDecodeMatchesNonAlignedEdgeSize() {
    // 260x260 = 67,600 pixels triggers parallel row path AND odd block edge.
    var bx = (260 + 3) >> 2;
    var by = (260 + 3) >> 2;
    var raw = new byte[bx * by * 16];
    new Random(123).NextBytes(raw);

    using var img = DxtDecoder.DecodeDxt5(raw, 260, 260);
    Assert.That(img.Width, Is.EqualTo(260));
    Assert.That(img.Height, Is.EqualTo(260));
    Assert.That(
        TransparencyTypeUtil.GetDxtTransparencyType(PixelFormat.DXT5, raw, 260, 260),
        Is.EqualTo(TransparencyTypeUtil.GetTransparencyType(img)));
  }

  private static void AssertDxtTransparencyMatchesDecoded_(
      PixelFormat format,
      int width,
      int height,
      byte[] bytes,
      TransparencyType expected) {
    using var compressed = new DxtCompressedImage(format, width, height, bytes);
    Assert.That(TransparencyTypeUtil.GetTransparencyType(compressed),
                Is.EqualTo(expected));
    using var decoded = compressed.AsRgba32Image();
    Assert.That(TransparencyTypeUtil.GetTransparencyType(decoded),
                Is.EqualTo(expected));
    Assert.That(compressed.Equals(decoded), Is.True);
  }

  private static byte[] BuildTestDdsDxt5(int width, int height, int mipCount) {
    var payloadSize = 0;
    for (var i = 0; i < mipCount; ++i) {
      var mw = Math.Max(1, width >> i);
      var mh = Math.Max(1, height >> i);
      payloadSize += ((mw + 3) >> 2) * ((mh + 3) >> 2) * 16;
    }

    var buf = new byte[128 + payloadSize];
    "DDS "u8.CopyTo(buf);
    BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(4), 124);
    BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(8), 0x000A1007);
    BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(12), height);
    BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(16), width);
    BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(28), mipCount);
    BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(76), 32);
    BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(80), 4);
    Encoding.ASCII.GetBytes("DXT5", buf.AsSpan(84, 4));
    BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(108), 0x401008);
    new Random(7).NextBytes(buf.AsSpan(128));
    return buf;
  }
}

