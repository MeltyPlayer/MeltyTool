using System;
using System.IO;
using System.IO.Compression;

using schema.binary;

namespace fin.compression;

public sealed class GZipBinaryTransform : IBinaryTransform {
  public byte[] Decode(ReadOnlySpan<byte> encoded) {
    using var input = new MemoryStream(encoded.ToArray());
    using var gz = new GZipStream(input, CompressionMode.Decompress);
    using var output = new MemoryStream();
    gz.CopyTo(output);
    return output.ToArray();
  }

  public byte[] Encode(ReadOnlySpan<byte> decoded) {
    using var output = new MemoryStream();
    using (var gz = new GZipStream(output,
                                   CompressionLevel.Optimal,
                                   leaveOpen: true)) {
      gz.Write(decoded);
    }

    return output.ToArray();
  }
}

