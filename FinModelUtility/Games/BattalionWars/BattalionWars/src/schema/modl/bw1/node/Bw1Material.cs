using fin.schema;

using schema.binary;
using schema.binary.attributes;

namespace modl.schema.modl.bw1.node;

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
  ///   0x28-byte material attribute block (offset +0x20..+0x47, LittleEndian):
  ///   <list type="bullet">
  ///     <item>+0x00 (u32): Copied to <c>mat+0x0C</c> (0x801D160C / file 0x1CE60C) for dedup (0x801D1A1C / file 0x1CEA1C) and GXSetChanMatColor (0x801D21D8 / file 0x1CF1D8 -> 0x80164780); always 0xFFFFFFFF in BW1 assets.</item>
  ///     <item>+0x04 (u32): Unused by 0x801D1418; always 0xFFFFFFFF in BW1 assets.</item>
  ///     <item>+0x08 (u32): Attribute (key, val) pair count (&lt;= 7, always 7 in BW1 assets; 0x801D14AC / file 0x1CE4AC).</item>
  ///     <item>+0x0C..+0x27 (7 x (u16 key, u16 val)): Parsed in loop 0x801D14C4..0x801D15DC (file 0x1CE4C4..0x1CE5DC):
  ///       key 1 (0x801D1508 / file 0x1CE508): Texture wrap mode (<c>slot = val &gt;&gt; 8</c>, stored at <c>mat[0x1E+slot]</c>, bound via 0x801E2214 -> 0x80164FD4 GXInitTexObjWrapMode);
  ///       key 2 (0x801D1514 / file 0x1CE514): Blend mode (<c>mat[0x1C+slot]</c>: 1/4=alpha, 2=additive+flag 0x01, 3=subtract+flag 0x01, 5=inv-alpha, 6=one/srcalpha, 7=zero/one; 0x801D1D48 / file 0x1CED48 -> 0x80166A98 GXSetBlendMode);
  ///       key 3 (0x801D1528 / file 0x1CE528): 5-bit shader/render category packed into <c>mat+0x10</c> bits 19..23 via 0x801D1FB4 (file 0x1CEFB4), values 1..4;
  ///       key 5 (0x801D1538 / file 0x1CE538): Z-mode via 0x801D1F40 (file 0x1CEF40) -> <c>mat[0x13]</c> (0->0, 2->1, 1/other->2; bound via 0x80163768);
  ///       key 6 (0x801D1580 / file 0x1CE580): Reflection/envmap enable (if != 0, <c>mat[0x12] |= 0x38</c>, texgen via 0x801D1E80 &amp; 0x801D4D64);
  ///       key 7 (0x801D1598 / file 0x1CE598): Lighting/flags (if != 0, <c>mat[0x12] |= 0x08</c>; if == 1, clears <c>mat[0x12] &amp; 0x02</c> to disable dynamic lighting at 0x801D314C / file 0x1D014C).</item>
  ///   </list>
  /// </summary>
  [Unknown]
  public byte[] Data { get; } = new byte[0x28];
}