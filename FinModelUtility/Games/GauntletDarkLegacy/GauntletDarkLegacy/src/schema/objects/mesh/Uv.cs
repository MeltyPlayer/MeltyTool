using System.Numerics;

using schema.binary;
using schema.binary.attributes;

namespace gdl.schema.objects.mesh;

/// <summary>
///   Shamelessly stolen from:
///   https://github.com/haekb/gdl-tools/blob/master/Addons/GDLFormat/Models/Objects.gd#L334
/// </summary>
[BinarySchema]
public sealed partial class Uv : IBinaryDeserializable {
  [Ignore]
  [ProvideToContext]
  private SignalMode Mode_ { get; }

  [Ignore]
  private bool IsLmUv_ => this.Mode_ == SignalMode.UINT16_LMUV;

  public Uv(SignalMode mode) {
    this.Mode_ = mode;
  }

  [BinaryConverter<UvVectorConverter>]
  public Vector2 Value { get; private set; }

  [RIf(nameof(IsLmUv_))]
  [BinaryConverter<LmUvVectorConverter>]
  public Vector2? LightmapUv { get; private set; }

  private sealed class UvVectorConverter([InjectFromContext] SignalMode mode)
      : IBinaryConverter<Vector2> {
    public Vector2 Read(IBinaryReader br) {
      return mode switch {
          SignalMode.UINT8_UV    => new(br.ReadByte() / 128f, br.ReadByte() / 128f),
          SignalMode.UINT16_UV   => new(br.ReadUInt16() / 128f, br.ReadUInt16() / 128f),
          SignalMode.UINT32_UV   => new(br.ReadUInt32() / 128f, br.ReadUInt32() / 128f),
          SignalMode.UINT16_LMUV => new(br.ReadUInt16() / 128f, br.ReadUInt16() / 128f),
          _                      => throw new ArgumentOutOfRangeException(nameof(mode), mode, null),
      };
    }

    public void Write(IBinaryWriter bw, Vector2 value)
      => throw new NotSupportedException();
  }

  private readonly struct LmUvVectorConverter : IBinaryConverter<Vector2> {
    public Vector2 Read(IBinaryReader br)
      => new(br.ReadUInt16() / 32768f, br.ReadUInt16() / 32768f);

    public void Write(IBinaryWriter bw, Vector2 value)
      => throw new NotSupportedException();
  }
}