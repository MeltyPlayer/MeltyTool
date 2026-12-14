using System;
using System.Buffers;
using System.IO;
using System.IO.Compression;

using schema.binary;

namespace fin.compression;

public sealed class GZipBinaryTransform : IBinaryTransform {
  public void Decode(ReadOnlySpan<byte> encoded, IBufferWriter<byte> decoded) {
    using var input = new MemoryStream(encoded.ToArray());
    using var gz = new GZipStream(input, CompressionMode.Decompress);
    while (true) {
      var span = decoded.GetSpan(4096);
      var read = gz.Read(span);
      if (read == 0) {
        break;
      }

      decoded.Advance(read);
    }
  }

  public void Encode(ReadOnlySpan<byte> decoded, IBufferWriter<byte> encoded) {
    using var output = new MemoryStream();
    using (var gz = new GZipStream(output,
                                   CompressionLevel.Optimal,
                                   leaveOpen: true)) {
      gz.Write(decoded);
    }

    if (output.TryGetBuffer(out var seg)) {
      encoded.Write(seg);
    } else {
      encoded.Write(output.ToArray());
    }
  }
}

