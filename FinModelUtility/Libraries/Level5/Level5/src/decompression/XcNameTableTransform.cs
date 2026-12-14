using System;
using System.Buffers;

using fin.compression;

using schema.binary;

namespace level5.decompression;

public sealed class XcNameTableTransform : IBinaryTransform {
  public void Decode(ReadOnlySpan<byte> encoded, IBufferWriter<byte> decoded) {
    if (new ZlibArrayToArrayDecompressor().TryDecompress(encoded.ToArray(),
                                                         out var nameTable)) {
      decoded.Write(nameTable);
      return;
    }

    decoded.Write(new LzssDecompressor().Decompress(encoded));
  }

  public void Encode(ReadOnlySpan<byte> decoded, IBufferWriter<byte> encoded)
    => throw new NotSupportedException();
}

