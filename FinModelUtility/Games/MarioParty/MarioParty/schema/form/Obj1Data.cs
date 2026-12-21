using fin.schema;
using fin.util.types;

using schema.binary;
using schema.binary.attributes;

namespace mp64.schema.form;

/// <summary>
///   Shamelessly stolen from:
///   https://github.com/PartyPlanner64/PartyPlanner64/blob/980d043217823d0e5901ee93d3a50e36f728db10/packages/lib/models/FORM.ts#L223
/// </summary>
[BinarySchema]
public sealed partial class Obj1Data : IBinaryDeserializable {
  private ushort objCount_;

  [Unknown]
  public ushort Unk0 { get; set; }

  [RElementCount(nameof(objCount_))]
  private Obj1Entry[] entries_;

  [Ignore]
  public IObject[] Objects => Array.ConvertAll(this.entries_, e => e.Object);

  [BinarySchema]
  public sealed partial class Obj1Entry : IBinaryDeserializable {
    private ushort size_;
    public byte Type { get; set; }
    public ushort GlobalIndex { get; set; }

    [RScopedSize(nameof(size_), IncludedHeaderBytes = 3)]
    [SwitchOn(nameof(Type))]
    [SwitchCase((byte) 0x10, typeof(Object0x10))]
    [SwitchCase((byte) 0x3a, typeof(Object0x3a))]
    [SwitchCase((byte) 0x3d, typeof(Object0x3d))]
    [SwitchCase((byte) 0x61, typeof(Object0x61))]
    [SwitchCase(typeof(NoopObject), (byte) 0x3b, (byte) 0x3e, (byte) 0x5d)]
    public IObject Object { get; set; }
  }
}

[UnionCandidate]
public interface IObject {
  byte Type { get; }
  ushort GlobalIndex { get; }
  Transform? Transform { get; }
}

public abstract class BObject : IObject, IChildOf<Obj1Data.Obj1Entry> {
  [Ignore]
  public Obj1Data.Obj1Entry Parent { get; set; }

  [SwitchTag]
  public byte Type { get; set; }

  [Ignore]
  public ushort GlobalIndex => this.Parent.GlobalIndex;

  [Ignore]
  public abstract Transform? Transform { get; }
}

[BinarySchema]
public sealed partial class NoopObject : BObject, IBinaryDeserializable {
  [Ignore]
  public override Transform? Transform => null;
}

[BinarySchema]
public sealed partial class Object0x10 : BObject, IBinaryDeserializable {
  public ushort SkeletonGlobalIndex { get; set; }
  public override Transform Transform { get; } = new();
}

[BinarySchema]
public sealed partial class Object0x3a : BObject, IBinaryDeserializable {
  public byte Unk0 { get; set; }
  public ushort FaceIndex { get; set; }
  public ushort FaceCount { get; set; }
  public override Transform Transform { get; } = new();
}

[BinarySchema]
public sealed partial class Object0x3d : BObject, IBinaryDeserializable {
  [ElementCount<ushort>]
  public ushort[] Children { get; set; }

  public override Transform Transform { get; } = new();
}

[BinarySchema]
public sealed partial class Object0x61 : BObject, IBinaryDeserializable {
  public override Transform Transform { get; } = new();
}