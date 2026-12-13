using System.Numerics;

using fin.schema.color;

using schema.binary;
using schema.binary.attributes;

namespace mkdd.schema.bol;

[BinarySchema]
[Magic("0015")]
[Endianness(Endianness.BigEndian)]
public partial class Bol : IBinaryDeserializable {
  public byte TiltSetting { get; set; }
  public Rgb24 AmbientColor { get; set; }
  public Rgba32 LightColor { get; set; }
  public Vector3 LightPosition { get; set; }
  public byte LapCount { get; set; }
  public byte CourseId { get; set; }
  private ushort routeEntryCount_;
  private ushort checkpointGroupCount_;
  private ushort objectEntryCount_;
  private ushort areaEntryCount_;
  private ushort cameraEntryCount_;
  private ushort pathEntryCount_;
  private ushort respawnEntryCount_;
  public byte FogType { get; set; }
  public Rgb24 FogColor { get; set; }
  public float FogStartZ { get; set; }
  public float FogEndZ { get; set; }

  [IntegerFormat(IntegerType.Byte)]
  public bool LodBiasEnabled { get; set; }

  public byte Unk0 { get; set; }

  [IntegerFormat(IntegerType.Byte)]
  public bool SnowEnabled { get; set; }

  public Argb32 ShadowColor { get; set; }
  private byte startingPointCount_;
  public byte SkyFollowFlag { get; set; }
  private byte lightParamEntryCount_;
  private byte mgParamEntryCount_;
  public byte Unk1 { get; set; }
  [PadStart(4)]
  private readonly uint routesOffset_ = 0x7C;
  private uint checkpointGroupingsOffset_;
  private uint pathsOffset_;
  private uint pathPointsOffset_;
  private uint objectsOffset_;
  private uint startingPointsOffset_;
  private uint areasOffset_;
  private uint camerasOffset_;
  private uint respawnPointsOffset_;
  private uint lightParamsOffset_;
  [PadEnd(12)]
  private uint mgParamsOffset_;

  [RAtPointer(nameof(objectsOffset_))]
  [RElementCount(nameof(objectEntryCount_))]
  public Object[] Objects { get; set; }
}