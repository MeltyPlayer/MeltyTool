using System;
using System.Buffers;

using schema.binary;

namespace fin.compression;

public sealed class Lz77BinaryTransform : IStreamTransform {
  public void Decode(ReadOnlySpan<byte> encoded, IBufferWriter<byte> decoded) {
    using var br = new SchemaBinaryReader(encoded.ToArray());
    decoded.Write(new Lz77Decompressor().Decompress(br));
  }

  public void Encode(ReadOnlySpan<byte> decoded, IBufferWriter<byte> encoded)
    => throw new NotSupportedException();
}

