using fin.io;

using schema.binary;
using schema.binary.testing;

namespace fin.testing;

public static class SchemaTesting {
  public static Task<byte[]> GetSchemaBinaryWriterBytes(
      SchemaBinaryWriter bw)
    => BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

  public static Task WritesAndReadsIdentically<T>(
      T value,
      Endianness endianess = Endianness.LittleEndian,
      bool assertExactEndPositions = true)
      where T : IBinaryConvertible, new()
    => BinarySchemaAssert.WritesAndReadsIdentically(
        value,
        endianess,
        assertExactEndPositions);

  public static Task WritesAllAndReadsIdentically(
      Endianness endianness = Endianness.LittleEndian,
      params IBinaryConvertible[] values)
    => BinarySchemaAssert.WritesAllAndReadsIdentically(endianness, values);

  public static Task WritesAllAndReadsIdentically(
      Endianness endianness,
      bool assertExactEndPositions,
      params IBinaryConvertible[] values)
    => BinarySchemaAssert.WritesAllAndReadsIdentically(
        endianness,
        assertExactEndPositions,
        values);

  public static Task ReadsAndWritesIdentically<T>(
      IBinaryReader br,
      bool assertExactEndPositions = true)
      where T : IBinaryConvertible, new()
    => BinarySchemaAssert.ReadsAndWritesIdentically<T>(
        br,
        assertExactEndPositions);

  public static async Task ReadsAndWritesIdentically<T>(
      IReadOnlyStandaloneFile file,
      Endianness endianness = Endianness.LittleEndian,
      bool assertExactEndPositions = true)
      where T : IBinaryConvertible, new() {
    using var br = file.OpenReadAsBinary(endianness);
    await BinarySchemaAssert.ReadsAndWritesIdentically<T>(
        br,
        assertExactEndPositions);
  }

  public static async Task ReadsAndWritesIdentically<T>(
      IReadOnlyStandaloneFile file,
      T instance,
      Endianness endianness = Endianness.LittleEndian,
      bool assertExactEndPositions = true)
      where T : IBinaryConvertible {
    using var br = file.OpenReadAsBinary(endianness);
    await BinarySchemaAssert.ReadsAndWritesIdentically(
        br,
        instance,
        assertExactEndPositions);
  }
}