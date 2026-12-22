using System;
using System.Buffers;

using schema.binary;

namespace level5.decompression;

public sealed class Level5DecompressTransform : IStreamTransform {
  public void Decode(ReadOnlySpan<byte> encoded, IBufferWriter<byte> decoded) {
    new Level5Decompressor().TryDecompress(encoded.ToArray(), out var decompressed);
    decoded.Write(decompressed);
  }

  public void Encode(ReadOnlySpan<byte> decoded, IBufferWriter<byte> encoded)
    => throw new NotSupportedException();
}

