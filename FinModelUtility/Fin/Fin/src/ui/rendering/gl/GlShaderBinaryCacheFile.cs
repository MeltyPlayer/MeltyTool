using schema.binary;
using schema.binary.attributes;

namespace fin.ui.rendering.gl;

[BinarySchema]
public sealed partial class GlShaderBinaryCacheFile : IBinaryConvertible {
  public const uint EXPECTED_MAGIC = 0x42485346; // "FSHB"
  public const uint CURRENT_CACHE_FORMAT_VERSION = 1;
  public const uint CURRENT_SHADER_GENERATOR_VERSION = 1;

  public uint Magic { get; set; } = EXPECTED_MAGIC;
  public uint CacheFormatVersion { get; set; } = CURRENT_CACHE_FORMAT_VERSION;
  public uint ShaderGeneratorVersion { get; set; } =
    CURRENT_SHADER_GENERATOR_VERSION;

  public ulong VertexHashLo { get; set; }
  public ulong VertexHashHi { get; set; }
  public ulong FragmentHashLo { get; set; }
  public ulong FragmentHashHi { get; set; }

  [StringEncoding(TextEncoding.Utf8)]
  [CharCount<ushort>]
  public string DriverSignature { get; set; } = string.Empty;

  public int BinaryFormat { get; set; }

  [ElementCount<int>]
  public byte[] ProgramBinary { get; set; } = [];
}

