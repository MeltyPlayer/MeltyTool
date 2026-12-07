using level5.decompression;

using schema.binary;

namespace level5.schema;

/// <summary>
///   Level-5 3DS PICA200 lighting lookup table (<c>.lut</c> / <c>LUTC00</c>).
/// </summary>
public sealed class Lut {
  public const int SAMPLE_COUNT = 256;

  public byte FormatFlags { get; }
  public ushort DataOffset { get; }
  public float[] Values { get; }
  public float[] Deltas { get; }
  public bool IsConstant { get; }
  public float ConstantValue => this.Values[0];

  public Lut(float[] values,
             float[]? deltas = null,
             byte formatFlags = 0,
             ushort dataOffset = 0) {
    this.Values = values;
    this.Deltas = deltas ?? [];
    this.FormatFlags = formatFlags;
    this.DataOffset = dataOffset;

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

    var valueCount = Math.Min(SAMPLE_COUNT, decompressed.Length / sizeof(float));
    var values = new float[valueCount];
    for (var i = 0; i < valueCount; i++) {
      values[i] = BitConverter.ToSingle(decompressed, i * sizeof(float));
    }

    var deltaCount = Math.Min(
        SAMPLE_COUNT,
        Math.Max(0, decompressed.Length / sizeof(float) - SAMPLE_COUNT));
    var deltas = new float[deltaCount];
    for (var i = 0; i < deltaCount; i++) {
      deltas[i] = BitConverter.ToSingle(
          decompressed,
          (SAMPLE_COUNT + i) * sizeof(float));
    }

    return new Lut(values, deltas, formatFlags, dataOffset);
  }

  public static Lut CreateConstant(float value) {
    var values = new float[SAMPLE_COUNT];
    Array.Fill(values, value);
    return new Lut(values);
  }
}
