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

  [Unknown]
  public int[] Unknown1C { get; }

  public int[] LutSelects { get; }

  [Unknown]
  public int[] Unknown44 { get; }

  [Unknown]
  public int[] Unknown60 { get; }

  public Vector3 Ambient { get; }
  public Vector3 Emission { get; }
  public Vector3 Diffuse { get; }
  public Vector3 Specular0 { get; }
  public Vector3 Specular1 { get; }

  [Unknown]
  public uint UnknownBC { get; }

  public bool LightingConfigFlag { get; }

  [Unknown]
  public uint[] UnknownC4 { get; }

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
    this.Unknown1C = body.Unknown1C;
    this.LutSelects = body.LutSelects;
    this.Unknown44 = body.Unknown44;
    this.Unknown60 = body.Unknown60;
    this.Ambient = body.Ambient;
    this.Emission = body.Emission;
    this.Diffuse = body.Diffuse;
    this.Specular0 = body.Specular0;
    this.Specular1 = body.Specular1;
    this.UnknownBC = body.UnknownBC;
    this.LightingConfigFlag = body.LightingConfigFlag ?? false;
    this.UnknownC4 = body.UnknownC4 ?? [];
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
    public int[] Unknown1C { get; private set; } = [];

    [ElementCount(7)]
    public int[] LutSelects { get; private set; } = [];

    [ElementCount(7)]
    public int[] Unknown44 { get; private set; } = [];

    [ElementCount(8)]
    public int[] Unknown60 { get; private set; } = [];

    public Vector3 Ambient { get; private set; }
    public Vector3 Emission { get; private set; }
    public Vector3 Diffuse { get; private set; }
    public Vector3 Specular0 { get; private set; }
    public Vector3 Specular1 { get; private set; }

    public uint UnknownBC { get; private set; }

    [RIfRemainingBytesAtLeast(4)]
    [IntegerFormat(IntegerType.Int32)]
    public bool? LightingConfigFlag { get; private set; }

    [RIfRemainingBytesAtLeast(32)]
    [ElementCount(8)]
    public uint[]? UnknownC4 { get; private set; }

    [RIfRemainingBytesAtLeast(4)]
    public uint? MaterialHash { get; private set; }
  }
}
