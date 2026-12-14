using modl.schema.modl.common;

using schema.binary;
using schema.binary.attributes;

namespace modl.schema.modl.bw1.node;

/// <summary>
///   Material attribute keys parsed in loop 0x801D14C4..0x801D15DC (file 0x1CE4C4..0x1CE5DC).
/// </summary>
public enum Bw1MaterialPropertyKey : ushort {
  /// <summary>
  ///   Texture wrap mode (0x801D1508 / file 0x1CE508): <c>slot = val &gt;&gt; 8</c>, stored at <c>mat[0x1E+slot]</c>.
  ///   At 0x801D1D08 (file 0x1CED08), bit 0 is inverted ClampU (<c>(mode ^ 1) &amp; 1</c>) and bit 2 is inverted
  ///   ClampV (<c>((mode ^ 4) &gt;&gt; 2) &amp; 1</c>), so 0 maps to GX_REPEAT on both axes via
  ///   0x801E2214 -> 0x80164FD4 (GXInitTexObjWrapMode).
  /// </summary>
  WRAP_MODE = 1,

  /// <summary>
  ///   Blend mode (0x801D1514 / file 0x1CE514): stored at <c>mat[0x1C+slot]</c> (1/4=alpha, 2=additive+flag 0x01,
  ///   3=subtract+flag 0x01, 5=inv-alpha, 6=one/srcalpha, 7=zero/one; 0x801D1D48 / file 0x1CED48 -> 0x80166A98 GXSetBlendMode).
  /// </summary>
  BLEND_MODE = 2,

  /// <summary>
  ///   5-bit shader/render category (0x801D1528 / file 0x1CE528) packed into <c>mat+0x10</c> bits 19..23 via 0x801D1FB4 (file 0x1CEFB4), values 1..4.
  /// </summary>
  SHADER_CATEGORY = 3,

  /// <summary>
  ///   Cull mode (0x801D1538 / file 0x1CE538) via 0x801D1F40 (file 0x1CEF40) -> <c>mat[0x13]</c> (0->0 GX_CULL_NONE,
  ///   2->1 GX_CULL_FRONT, 1/other->2 GX_CULL_BACK; bound via 0x80163768 / file 0x160768 GXSetCullMode).
  /// </summary>
  CULL_MODE = 5,

  /// <summary>
  ///   Reflection/envmap enable (0x801D1580 / file 0x1CE580): if != 0, <c>mat[0x12] |= 0x38</c>, texgen via 0x801D1E80 &amp; 0x801D4D64.
  /// </summary>
  REFLECTION_ENABLE = 6,

  /// <summary>
  ///   Lighting/flags (0x801D1598 / file 0x1CE598): if != 0, <c>mat[0x12] |= 0x08</c>;
  ///   if == 1, clears <c>mat[0x12] &amp; 0x02</c> to disable dynamic lighting at 0x801D24EC / 0x801D314C (file 0x1CF4EC / 0x1D014C).
  /// </summary>
  LIGHTING_FLAGS = 7,
}

[BitFieldSchema<ushort>]
public partial struct Bw1MaterialSlotValue : IBinaryConvertible {
  [Bits(8)]
  public partial byte Mode { get; set; }

  [Bits(8)]
  public partial byte Slot { get; set; }
}

[BinarySchema]
public partial struct Bw1MaterialProperty : IBinaryConvertible {
  public Bw1MaterialPropertyKey Key { get; set; }
  public ushort Value { get; set; }

  [Ignore]
  public Bw1MaterialSlotValue AsSlotValue => new() { RawValue = this.Value };
}

/// <summary>
///   BW1 material entry (0x48 bytes, LittleEndian on disk; swapped by 0x801B16E4 / file 0x1AE6E4
///   and parsed by 0x801D1418..0x801D1638 / file 0x1CE418..0x1CE638).
/// </summary>
[BinarySchema]
public sealed partial class Bw1Material : IBwMaterial, IBinaryConvertible {
  [CharCount(0x10)]
  public string Texture1 { get; set; } = "";

  [CharCount(0x10)]
  public string Texture2 { get; set; } = "";

  /// <summary>
  ///   +0x20 (u32): Copied to <c>mat+0x0C</c> (0x801D160C / file 0x1CE60C) for dedup (0x801D1A1C / file 0x1CEA1C)
  ///   and GXSetChanMatColor (0x801D21D8 / file 0x1CF1D8 -> 0x80164780); always 0xFFFFFFFF in BW1 assets.
  /// </summary>
  public uint MaterialColor { get; set; }

  /// <summary>
  ///   +0x24 (u32): Unused by 0x801D1418; always 0xFFFFFFFF in BW1 assets.
  /// </summary>
  public uint Unused { get; set; }

  /// <summary>
  ///   +0x28 (u32): Attribute (key, val) pair count (&lt;= 7, always 7 in BW1 assets; 0x801D14AC / file 0x1CE4AC).
  /// </summary>
  public uint PropertyCount { get; set; }

  /// <summary>
  ///   +0x2C..+0x47: 7 fixed attribute (key, value) slots; first <see cref="PropertyCount"/> are active.
  /// </summary>
  [ElementCount(7)]
  public Bw1MaterialProperty[] Properties { get; set; } = [];
}