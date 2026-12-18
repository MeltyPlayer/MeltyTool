using System;
using System.IO;
using System.Text;

using fin.io;

using NUnit.Framework;

using UoT.memory;

using Assert = NUnit.Framework.Assert;

namespace uni;

public sealed class ZSegmentsTests {
  private sealed class MemoryStandaloneFile(string fullPath, byte[] data)
      : IStandaloneFile {
    public string FullPath => fullPath;
    public ReadOnlySpan<char> Name => Path.GetFileName(fullPath);
    public string DisplayFullPath => fullPath;
    public bool Exists => true;

    public Stream OpenRead() => new MemoryStream(data, writable: false);
    public Stream OpenWrite() => throw new NotSupportedException();
    public bool Equals(IStandaloneFile? other) => ReferenceEquals(this, other);
  }

  [Test]
  public void TestInitializeFromFileSkipsUnalignedHeadersAcross64KbChunkBoundary() {
    const int headerOffset = 65536 + 16;
    var rom = new byte[headerOffset + 0x40];

    // Unaligned occurrences (must be ignored by 16-byte alignment check)
    Encoding.ASCII.GetBytes("zelda@").CopyTo(rom, 3);
    Encoding.ASCII.GetBytes("zelda@").CopyTo(rom, 65536 - 3);
    Encoding.ASCII.GetBytes("zelda@").CopyTo(rom, 65536 + 5);

    // Aligned occurrence in second 64 KB chunk:
    // +0x00: "zelda@"
    // +0x0d: 0x00 padding, then buildDate starting with '0' ((byte)'0' >> 4 == 3)
    // +0x20 from buildDate start: terminating segment (start = 0, end = 0)
    Encoding.ASCII.GetBytes("zelda@").CopyTo(rom, headerOffset);
    var buildDateOffset = headerOffset + 0x10;
    Encoding.ASCII.GetBytes("00-07-31 17:04:16").CopyTo(rom, buildDateOffset);

    var file = new MemoryStandaloneFile("fake_oot.z64", rom);
    var segments = ZSegments.InitializeFromFile(file);

    Assert.That(segments.Objects.Count, Is.EqualTo(0));
    Assert.That(segments.Scenes.Count, Is.EqualTo(0));
  }
}

