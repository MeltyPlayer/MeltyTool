using level5.decompression;

using schema.binary;

namespace level5.schema;

/// <summary>
///   Level-5 3DS PICA200 lighting lookup table (<c>.lut</c> / <c>LUTC00</c>),
///   typically stored in <c>fix.xr</c> as <c>%03d.lut</c>.
///   Parsed at ExeFS VA 0x002487CC (file 0x1587CC) via loader at VA 0x002263DC
///   (file 0x1363DC): 0x10-byte LUTC header followed by a Level-5 compressed
///   0x800-byte payload containing 256 sample values and 256 deltas.
/// </summary>
public sealed class Lut {
  public const int SAMPLE_COUNT = 256;

  public byte FormatFlags { get; }
  public float[] Values { get; }
  public bool IsConstant { get; }
  public float ConstantValue => this.Values[0];

  public Lut(float[] values, byte formatFlags = 0) {
    this.Values = values;
    this.FormatFlags = formatFlags;

    var first = values.Length > 0 ? values[0] : 0f;
    var isConstant = true;
    for (var i = 1; i < values.Length; i++) {
      if (MathF.Abs(values[i] - first) > 1e-5f) {
        isConstant = false;
        break;
      }
    }
    this.IsConstant = isConstant;
  }

  public static Lut Parse(byte[] data) {
    using var r = new SchemaBinaryReader(new MemoryStream(data),
                                         Endianness.LittleEndian);
    r.AssertString("LUTC");
    r.ReadUInt32(); // "00\0\0"
    var formatFlags = r.ReadByte();
    r.ReadByte();
    var dataOffset = r.ReadUInt16();

    var payload = data.AsSpan(dataOffset).ToArray();
    if (!new Level5Decompressor().TryDecompress(payload, out var decompressed)) {
      decompressed = payload;
    }

    var count = Math.Min(SAMPLE_COUNT, decompressed.Length / sizeof(float));
    var values = new float[count];
    for (var i = 0; i < count; i++) {
      values[i] = BitConverter.ToSingle(decompressed, i * sizeof(float));
    }

    return new Lut(values, formatFlags);
  }

  public static Lut CreateConstant(float value) {
    var values = new float[SAMPLE_COUNT];
    Array.Fill(values, value);
    return new Lut(values);
  }
}
