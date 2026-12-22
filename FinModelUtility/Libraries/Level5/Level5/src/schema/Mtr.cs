using System.IO;
using System.Numerics;
using fin.io;
using fin.schema;
using level5.decompression;
using schema.binary;
using schema.binary.attributes;

namespace level5.schema;

/// <summary>
///   Level-5 3DS material parameters (<c>.mtr</c> / <c>MTRC00</c>).
/// </summary>
public sealed partial class Mtr {
  public ushort DataOffset { get; }
  public ushort[] EmbeddedLutOffsets { get; }

  public int[] LutAbsFlags { get; }

  /// <summary>
  ///   Enable flags for lighting LUTs (<c>[0]=D0, [1]=D1, [2]=Refl</c>), mapping
  ///   to PICA200 <c>GPUREG_LIGHTING_CONFIG1</c> (0x01C4) LUT disable bits.
  /// </summary>
  public int[] LutEnabledFlags { get; }

  public int[] LutSelects { get; }

  /// <summary>
  ///   LUT input scale exponents for indices 0..6 (<c>D0, D1, SP, FR, RB, RG,
  ///   RR</c>), written to <c>GPUREG_LIGHTING_LUTINPUT_SCALE</c> (0x01D2).
  /// </summary>
  public int[] LutScales { get; }

  /// <summary>
  ///   LUT config words: <c>[0..6]</c> are reserved runtime LUT handle slots and
  ///   <c>[7]</c> encodes bits 4..8 of <c>GPUREG_LIGHTING_CONFIG0</c> (0x01C3),
  ///   including <c>fresnel_selector</c>.
  /// </summary>
  public int[] LutConfigWords { get; }

  public uint FresnelSelectorBits => (uint) (this.LutConfigWords[7] & 0x1F);

  public Vector3 Ambient { get; }
  public Vector3 Emission { get; }
  public Vector3 Diffuse { get; }
  public Vector3 Specular0 { get; }
  public Vector3 Specular1 { get; }

  /// <summary>
  ///   Light environment configuration (<c>0..7</c>), shifted into bits 24..26
  ///   of <c>GPUREG_LIGHTING_CONFIG0</c> (0x01C3).
  /// </summary>
  public uint LightEnvConfig { get; }

  /// <summary>
  ///   Maps to bit 18 (<c>shadow_invert</c>) of <c>GPUREG_LIGHTING_CONFIG0</c>
  ///   (0x01C3).
  /// </summary>
  public bool LightingConfigFlag { get; }

  /// <summary>
  ///   8 words packed into <c>GPUREG_LIGHTING_CONFIG0</c> (0x01C3) at ELF
  ///   0x0030eeac..0x0030ef74: <c>[0]</c> shadow_primary (bit 16 + enable bit 0),
  ///   <c>[1]</c> shadow_secondary (bit 17 + enable bit 0), <c>[2]</c>
  ///   shadow_alpha (bit 19 + enable bit 0), <c>[3]</c> OR'd with
  ///   <c>[5]==0</c> -> disable_bump_renorm (bit 30), <c>[4]</c> bump_mode
  ///   (bits 22..23), <c>[5]</c> bit 28 / gates bit 30, <c>[6]</c>
  ///   clamp_highlights (bit 27), <c>[7]</c> bump_selector (bits 2..3).
  /// </summary>
  public uint[] LightingConfigFlags { get; }

  public uint MaterialHash { get; }

  public Mtr(IReadOnlyStandaloneFile file) : this(file.ReadAllBytes()) {}

  public Mtr(byte[] rawData) {
    using var er = new SchemaBinaryReader(new MemoryStream(rawData),
                                          Endianness.LittleEndian);
    var parsed = er.ReadNew<MtrFile_>();
    this.DataOffset = parsed.DataOffset;
    this.EmbeddedLutOffsets = parsed.EmbeddedLutOffsets;

    var body = parsed.Body;
    this.LutAbsFlags = body.LutAbsFlags;
    this.LutEnabledFlags = body.LutEnabledFlags;
    this.LutSelects = body.LutSelects;
    this.LutScales = body.LutScales;
    this.LutConfigWords = body.LutConfigWords;
    this.Ambient = body.Ambient;
    this.Emission = body.Emission;
    this.Diffuse = body.Diffuse;
    this.Specular0 = body.Specular0;
    this.Specular1 = body.Specular1;
    this.LightEnvConfig = body.LightEnvConfig;
    this.LightingConfigFlag = body.LightingConfigFlag ?? false;
    this.LightingConfigFlags = body.LightingConfigFlags ?? [];
    this.MaterialHash = body.MaterialHash ?? 0;
  }

  [BinarySchema]
  private sealed partial class MtrFile_ : IBinaryDeserializable {
    private readonly string magic_ = "MTRC00";

    [SkipToPosition(8)]
    public ushort DataOffset { get; private set; }

    [ElementCount(7)]
    public ushort[] EmbeddedLutOffsets { get; private set; } = [];

    [RAtPointer(nameof(DataOffset))]
    [StreamTransform<Level5DecompressTransform>]
    public MtrBody_ Body { get; } = new();
  }

  [BinarySchema]
  private sealed partial class MtrBody_ : IBinaryDeserializable {
    [ElementCount(7)]
    public int[] LutAbsFlags { get; private set; } = [];

    [ElementCount(3)]
    public int[] LutEnabledFlags { get; private set; } = [];

    [ElementCount(7)]
    public int[] LutSelects { get; private set; } = [];

    [ElementCount(7)]
    public int[] LutScales { get; private set; } = [];

    [ElementCount(8)]
    public int[] LutConfigWords { get; private set; } = [];

    public Vector3 Ambient { get; private set; }
    public Vector3 Emission { get; private set; }
    public Vector3 Diffuse { get; private set; }
    public Vector3 Specular0 { get; private set; }
    public Vector3 Specular1 { get; private set; }

    public uint LightEnvConfig { get; private set; }

    [RIfRemainingBytesAtLeast(4)]
    [IntegerFormat(IntegerType.Int32)]
    public bool? LightingConfigFlag { get; private set; }

    [RIfRemainingBytesAtLeast(32)]
    [ElementCount(8)]
    public uint[]? LightingConfigFlags { get; private set; }

    [RIfRemainingBytesAtLeast(4)]
    public uint? MaterialHash { get; private set; }
  }
}
