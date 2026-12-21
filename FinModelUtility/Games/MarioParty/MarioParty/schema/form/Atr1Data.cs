using fin.schema;

using schema.binary;
using schema.binary.attributes;

namespace mp64.schema.form;

/// <summary>
///   Shamelessly stolen from:
///   https://github.com/PartyPlanner64/PartyPlanner64/blob/980d043217823d0e5901ee93d3a50e36f728db10/packages/lib/models/FORM.ts#L372
/// </summary>
[BinarySchema]
public sealed partial class Atr1Data : IBinaryDeserializable {
  [ElementCount<ushort>]
  public Attribute[] Attributes { get; set; }
}

public enum WrapBehavior : byte {
  MIRRORED_REPEAT = 0x2c,
  REPEAT = 0x2d,
  CLAMP = 0x2e,
}

[BinarySchema]
public sealed partial class Attribute : IBinaryConvertible {
  [WSizeOfMember(nameof(body_))]
  public ushort Size { get; set; }

  [RScopedSize(nameof(Size))]
  private Atr1Body_ body_ { get; } = new();

  [Ignore]
  public byte Unk0 {
    get => this.body_.Unk0;
    set => this.body_.Unk0 = value;
  }

  [Ignore]
  public ushort Unk1 {
    get => this.body_.Unk1;
    set => this.body_.Unk1 = value;
  }

  [Ignore]
  public WrapBehavior XBehavior {
    get => this.body_.XBehavior;
    set => this.body_.XBehavior = value;
  }

  [Ignore]
  public WrapBehavior YBehavior {
    get => this.body_.YBehavior;
    set => this.body_.YBehavior = value;
  }

  [Ignore]
  public byte Unk2 {
    get => this.body_.Unk2;
    set => this.body_.Unk2 = value;
  }

  [Ignore]
  public ushort Unk3 {
    get => this.body_.Unk3;
    set => this.body_.Unk3 = value;
  }

  [Ignore]
  public ushort BmpGlobalIndex {
    get => this.body_.BmpGlobalIndex;
    set => this.body_.BmpGlobalIndex = value;
  }

  [BinarySchema]
  private sealed partial class Atr1Body_ : IBinaryConvertible {
    [Unknown]
    public byte Unk0 { get; set; }

    [Unknown]
    public ushort Unk1 { get; set; }

    public WrapBehavior XBehavior { get; set; }
    public WrapBehavior YBehavior { get; set; }

    [Unknown]
    public byte Unk2 { get; set; }

    [Unknown]
    public ushort Unk3 { get; set; }

    public ushort BmpGlobalIndex { get; set; }
  }
}