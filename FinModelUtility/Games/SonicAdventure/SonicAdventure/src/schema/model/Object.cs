using System.Numerics;

using fin.schema.vector;

using schema.binary;
using schema.binary.attributes;

namespace sonicadventure.schema.model;

[Flags]
public enum ObjectFlags : uint {
  DISABLE_POSITION = 1 << 0,
  DISABLE_ROTATION = 1 << 1,
  DISABLE_SCALE = 1 << 2,
  DISABLE_RENDERING = 1 << 3,
  DISABLE_CHILDREN = 1 << 4,
  ZYX_ROTATIONS = 1 << 5,
  DISABLE_ANIMATIONS = 1 << 6,
  DISABLE_MORPHS = 1 << 7,
}

public sealed record SaKeyContext(uint Key);

/// <summary>
///   Shamelessly stolen from:
///   https://info.sonicretro.org/SCHG:Sonic_Adventure/Model_Format
/// </summary>
[BinarySchema]
[Endianness(Endianness.LittleEndian)]
public partial class Object : IBinaryDeserializable {
  [InjectFromContext]
  private SaKeyContext? keyContext_;

  [Ignore]
  private uint Key_ => this.keyContext_?.Key ?? 0;

  public ObjectFlags Flags { get; set; }
  private uint attachPointer_;

  public Vector3 Position { get; set; }
  public Vector3i Rotation { get; } = new();
  public Vector3 Scale { get; set; }

  private uint childPointer_;
  private uint relatePointer_;

  [RAtPointerOrNull(nameof(attachPointer_),
                     PointerOriginMember = nameof(Key_),
                     NullIfZeroResolved = true)]
  public Attach? Attach { get; set; }

  [RAtPointerOrNull(nameof(childPointer_),
                     PointerOriginMember = nameof(Key_),
                     NullIfZeroResolved = true)]
  public Object? FirstChild { get; set; }

  [RAtPointerOrNull(nameof(relatePointer_),
                     PointerOriginMember = nameof(Key_),
                     NullIfZeroResolved = true)]
  public Object? NextSibling { get; set; }
}