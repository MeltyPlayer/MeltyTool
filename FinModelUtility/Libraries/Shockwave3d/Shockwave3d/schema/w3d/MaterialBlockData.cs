using System.Numerics;

using schema.binary;
using schema.binary.attributes;

namespace shockwave3d.schema.w3d;

[BinarySchema]
public sealed partial class MaterialBlockData : INamedBlockData {
  [Skip]
  public BlockType Type => BlockType.MATERIAL;

  [StringLengthSource(SchemaIntegerType.UINT16)]
  public string Name { get; set; }

  public uint Attributes { get; set; }

  public Vector4 AmbientColor { get; set; }
  public Vector4 DiffuseColor { get; set; }
  public Vector4 SpecularColor { get; set; }
  public Vector4 EmissiveColor { get; set; }
  public float Shininess { get; set; }
  public float Opacity { get; set; }
}