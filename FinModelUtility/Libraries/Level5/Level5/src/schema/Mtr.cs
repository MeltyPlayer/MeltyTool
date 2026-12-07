using System;
using System.IO;
using System.Numerics;
using fin.io;
using fin.schema;
using level5.decompression;
using schema.binary;

namespace level5.schema;

/// <summary>
///   Level-5 3DS material parameters (<c>.mtr</c> / <c>MTRC00</c>).
/// </summary>
public sealed class Mtr {
  public ushort DataOffset { get; }
  public ushort[] EmbeddedLutOffsets { get; }

  public int[] LutAbsFlags { get; }

  [Unknown]
  public int[] Unknown1C { get; }

  public int[] LutSelects { get; }

  [Unknown]
  public int[] Unknown44 { get; }

  [Unknown]
  public int[] Unknown60 { get; }

  public Vector3 Ambient { get; }
  public Vector3 Emission { get; }
  public Vector3 Diffuse { get; }
  public Vector3 Specular0 { get; }
  public Vector3 Specular1 { get; }

  [Unknown]
  public uint UnknownBC { get; }

  public bool LightingConfigFlag { get; }

  [Unknown]
  public uint[] UnknownC4 { get; }

  public uint MaterialHash { get; }

  public Mtr(IReadOnlyStandaloneFile file) : this(file.ReadAllBytes()) {}

  public Mtr(byte[] rawData) {
    using var er = new SchemaBinaryReader(new MemoryStream(rawData),
                                          Endianness.LittleEndian);
    er.AssertString("MTRC00");
    er.Position = 8;
    this.DataOffset = er.ReadUInt16();
    this.EmbeddedLutOffsets = er.ReadUInt16s(7);

    var compressed = rawData.AsSpan(this.DataOffset).ToArray();
    var decompressed = new Level5Decompressor().Decompress(compressed);

    using var pr = new SchemaBinaryReader(new MemoryStream(decompressed),
                                          Endianness.LittleEndian);
    this.LutAbsFlags = pr.ReadInt32s(7);
    this.Unknown1C = pr.ReadInt32s(3);
    this.LutSelects = pr.ReadInt32s(7);
    this.Unknown44 = pr.ReadInt32s(7);
    this.Unknown60 = pr.ReadInt32s(8);

    this.Ambient = ReadVec3(pr);
    this.Emission = ReadVec3(pr);
    this.Diffuse = ReadVec3(pr);
    this.Specular0 = ReadVec3(pr);
    this.Specular1 = ReadVec3(pr);

    this.UnknownBC = pr.ReadUInt32();
    this.LightingConfigFlag = decompressed.Length >= 0xC4 &&
                              pr.ReadInt32() != 0;
    this.UnknownC4 = decompressed.Length >= 0xE4
        ? pr.ReadUInt32s(8)
        : [];
    this.MaterialHash = decompressed.Length >= 0xE8
        ? pr.ReadUInt32()
        : 0;
  }

  private static Vector3 ReadVec3(IBinaryReader r)
    => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
}
