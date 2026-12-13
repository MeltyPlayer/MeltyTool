using schema.binary;
using schema.binary.attributes;

namespace gdl.schema.worlds;

public interface IItemInstanceParams : IBinaryDeserializable;

[BinarySchema]
[PadEnd(6)]
public sealed partial class ContainerItemInstanceParams : IItemInstanceParams {
  public uint Index { get; set; }
  public ushort Value { get; set; }
}

[BinarySchema]
[PadEnd(8)]
public sealed partial class TrapItemInstanceParams : IItemInstanceParams {
  public ushort Damage { get; set; }
  public ushort Interval { get; set; }
}

[BinarySchema]
public sealed partial class EnemyItemInstanceParams : IItemInstanceParams {
  public ushort Strength { get; set; }
  public ushort Ai { get; set; }
  public float Radius { get; set; }
  public ushort Interval { get; set; }
  public ushort Dummy { get; set; }
}

[BinarySchema]
[PadEnd(4)]
public sealed partial class ExitItemInstanceParams : IItemInstanceParams {
  public uint Next { get; set; }

  [CharCount(4)]
  public string Description { get; set; }
}

[BinarySchema]
[PadEnd(4)]
public sealed partial class GeneratorItemInstanceParams : IItemInstanceParams {
  public ushort Strength { get; set; }
  public ushort Ai { get; set; }
  public ushort MaxEnemies { get; set; }
  public ushort Interval { get; set; }
}

[BinarySchema]
[PadEnd(8)]
public sealed partial class ObstacleItemInstanceParams : IItemInstanceParams {
  public ushort SubType { get; set; }
  public ushort Strength { get; set; }
}

[BinarySchema]
[PadEnd(10)]
public sealed partial class PowerupItemInstanceParams : IItemInstanceParams {
  public ushort Value { get; set; }
}

[BinarySchema]
public sealed partial class RotatorItemInstanceParams : IItemInstanceParams {
  public uint TargetWorldObjectIndex { get; set; }
  public float Speed { get; set; }
  public float Delta { get; set; }
}

[BinarySchema]
[PadEnd(2)]
public sealed partial class SoundItemInstanceParams : IItemInstanceParams {
  public float Radius { get; set; }
  public uint MusicArea { get; set; }
  public ushort Fade { get; set; }
  public ushort Flags { get; set; }
}

[BinarySchema]
[PadEnd(4)]
public sealed partial class TransporterItemInstanceParams : IItemInstanceParams {
  public uint Id { get; set; }
  public uint DestinationId { get; set; }
}

[BinarySchema]
public sealed partial class TriggerItemInstanceParams : IItemInstanceParams {
  public uint TargetWorldObjectIndex { get; set; }
  public ushort Flags { get; set; }
  public byte Radius { get; set; }
  public byte SoundId { get; set; }
  public byte Id { get; set; }
  public byte NextId { get; set; }
  public ushort StartY { get; set; }
  public ushort EndY { get; set; }
}

[BinarySchema]
[PadEnd(12)]
public sealed partial class UnimplementedItemInstanceParams : IItemInstanceParams {
}