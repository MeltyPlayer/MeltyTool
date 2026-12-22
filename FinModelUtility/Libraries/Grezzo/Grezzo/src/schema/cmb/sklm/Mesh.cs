using fin.schema;

using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.cmb.sklm;

[BinarySchema]
public sealed partial class Mesh : IBinaryConvertible {
  [InjectFromContext]
  private Version version_ { get; set; }

  public ushort shapeIndex;
  public byte materialIndex;
  public byte id;

  /// <summary>
  ///   LM3D-only field at +0x00 of the version-specific tail (0 in 4,951 of
  ///   5,203 checked LM3D meshes; small integers 1, 2, 3, ... otherwise).
  /// </summary>
  [Unknown]
  [RIf(nameof(version_), IfCompare.Equal, Version.LUIGIS_MANSION_3D)]
  public uint? unk0;

  /// <summary>
  ///   Hash of this mesh's name (GrezzoHashUtil.HashName), present in versions
  ///   > OoT3D. Matches nameHash1 across all 3,850 MM3D, 20,862 Ever Oasis,
  ///   and 5,203 LM3D checked meshes.
  /// </summary>
  [RIf(nameof(version_), IfCompare.Greater, Version.OCARINA_OF_TIME_3D)]
  public uint? nameHash0;

  /// <summary>
  ///   Hash of this mesh's name (GrezzoHashUtil.HashName), read into the
  ///   runtime mesh lookup table in MM3D (0x5E25CC) and LM3D (0x2F321C).
  /// </summary>
  [RIf(nameof(version_), IfCompare.Greater, Version.OCARINA_OF_TIME_3D)]
  public uint? nameHash1;

  /// <summary>
  ///   Hash of the bound material's name (matches Materials[materialIndex].nameHash),
  ///   present in Ever Oasis and LM3D (versions > MM3D).
  /// </summary>
  [RIf(nameof(version_), IfCompare.Greater, Version.MAJORAS_MASK_3D)]
  public uint? materialNameHash;

  /// <summary>
  ///   LM3D-only count (0, 1, or 2 observed) for the 8-entry (uint, uint)
  ///   table at the end of an LM3D mesh entry.
  /// </summary>
  [Unknown]
  [RIf(nameof(version_), IfCompare.Equal, Version.LUIGIS_MANSION_3D)]
  public uint? unkTailCount;

  /// <summary>
  ///   LM3D-only 64-byte table (8 pairs of uints, defaulting to (0xFF, 0xFFFFFFFF)).
  /// </summary>
  [Unknown]
  [RIf(nameof(version_), IfCompare.Equal, Version.LUIGIS_MANSION_3D)]
  [ElementCount(16)]
  public uint[]? unkTail;
}