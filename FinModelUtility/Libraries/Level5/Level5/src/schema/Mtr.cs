using System.IO;
using System.Numerics;
using fin.io;
using level5.decompression;
using schema.binary;

namespace level5.schema;

/// <summary>
///   Level-5 3DS material parameters (<c>.mtr</c> / <c>MTRC00</c>).
///   Parsed at ExeFS VA 0x001C518C (file 0x0D518C), packed into PICA material state
///   at ExeFS VA 0x0022B75C (file 0x13B75C) and 0x0022B63C (file 0x13B63C), with
///   default values (Ambient=0.2, Diffuse=0.8) initialized at ExeFS VA 0x0022BD58 (file 0x13BD58).
/// </summary>
public sealed class Mtr {
  public uint MaterialHash { get; }
  public Vector3 Ambient { get; }
  public Vector3 Emission { get; }
  public Vector3 Diffuse { get; }
  public Vector3 Specular0 { get; }
  public Vector3 Specular1 { get; }
  public int[] LutAbsFlags { get; }
  public int[] LutSelects { get; }

  public Mtr(IReadOnlyStandaloneFile file) : this(file.ReadAllBytes()) {}

  public Mtr(byte[] rawData) {
    using var er = new SchemaBinaryReader(new MemoryStream(rawData),
                                          Endianness.LittleEndian);
    er.AssertString("MTRC00");
    er.Position = 8;
    var dataOffset = er.ReadUInt16();

    var compressed = rawData.AsSpan(dataOffset).ToArray();
    var decompressed = new Level5Decompressor().Decompress(compressed);

    // ExeFS VA 0x0022B75C (file 0x13B75C) & 0x0030ED68 (file 0x21ED68):
    // +0x80: Ambient, +0x8C: Emission, +0x98: Diffuse, +0xA4: Specular0, +0xB0: Specular1.
    this.Ambient = ReadVec3(decompressed, 0x80);
    this.Emission = ReadVec3(decompressed, 0x8C);
    this.Diffuse = ReadVec3(decompressed, 0x98);
    this.Specular0 = ReadVec3(decompressed, 0xA4);
    this.Specular1 = ReadVec3(decompressed, 0xB0);

    this.LutAbsFlags = new int[7];
    for (var i = 0; i < 7; i++) {
      this.LutAbsFlags[i] = BitConverter.ToInt32(decompressed, i * 4);
    }

    this.LutSelects = new int[6];
    for (var i = 0; i < 6; i++) {
      this.LutSelects[i] = BitConverter.ToInt32(decompressed, 0x28 + i * 4);
    }

    this.MaterialHash = decompressed.Length >= 0xE8
        ? BitConverter.ToUInt32(decompressed, 0xE4)
        : 0;
  }

  private static Vector3 ReadVec3(byte[] data, int offset)
    => new(BitConverter.ToSingle(data, offset),
           BitConverter.ToSingle(data, offset + 4),
           BitConverter.ToSingle(data, offset + 8));
}
