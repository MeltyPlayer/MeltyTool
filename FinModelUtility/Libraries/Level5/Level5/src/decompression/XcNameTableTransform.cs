using System;

using fin.compression;

using schema.binary;

namespace level5.decompression;

public sealed class XcNameTableTransform : IBinaryTransform {
  public byte[] Decode(ReadOnlySpan<byte> encoded) {
    if (new ZlibArrayToArrayDecompressor().TryDecompress(encoded.ToArray(),
                                                         out var nameTable)) {
      return nameTable;
    }

    return new LzssDecompressor().Decompress(encoded);
  }

  public byte[] Encode(ReadOnlySpan<byte> decoded)
    => throw new NotSupportedException();
}

