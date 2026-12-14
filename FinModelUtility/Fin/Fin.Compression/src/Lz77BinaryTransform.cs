using System;

using schema.binary;

namespace fin.compression;

public sealed class Lz77BinaryTransform : IBinaryTransform {
  public byte[] Decode(ReadOnlySpan<byte> encoded) {
    using var br = new SchemaBinaryReader(encoded.ToArray());
    return new Lz77Decompressor().Decompress(br);
  }

  public byte[] Encode(ReadOnlySpan<byte> decoded)
    => throw new NotSupportedException();
}

