using System.IO;
using fin.io;
using level5.decompression;
using schema.binary;

namespace level5.schema;

/// <summary>
///   Level-5 3DS render/blend/depth attribute state (<c>.atr</c> / <c>ATRC01</c>).
///   Parsed around ExeFS VA 0x001FD054 (file 0x10D054) and 0x0024FD10 (file 0x15FD10).
/// </summary>
public sealed class Atr {
  public uint[] Words { get; }

  public Atr(IReadOnlyStandaloneFile file) : this(file.ReadAllBytes()) {}

  public Atr(byte[] rawData) {
    using var er = new SchemaBinaryReader(new MemoryStream(rawData),
                                          Endianness.LittleEndian);
    er.AssertString("ATRC01");
    er.Position = 8;
    var dataOffset = er.ReadUInt32();

    var compressed = rawData.AsSpan((int) dataOffset).ToArray();
    var decompressed = new Level5Decompressor().Decompress(compressed);

    var count = decompressed.Length / 4;
    this.Words = new uint[count];
    for (var i = 0; i < count; i++) {
      this.Words[i] = BitConverter.ToUInt32(decompressed, i * 4);
    }
  }
}
