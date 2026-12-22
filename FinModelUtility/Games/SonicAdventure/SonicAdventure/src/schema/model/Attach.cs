using System.Numerics;

using schema.binary;
using schema.binary.attributes;

namespace sonicadventure.schema.model;

/// <summary>
///   Shamelessly stolen from:
///   https://info.sonicretro.org/SCHG:Sonic_Adventure/Model_Format
/// </summary>
[BinarySchema]
public sealed partial class Attach : IBinaryDeserializable {
  [InjectFromContext]
  private SaKeyContext? keyContext_;

  [Ignore]
  private uint Key_ => this.keyContext_?.Key ?? 0;

  private uint verticesPointer_;
  private uint normalsPointer_;
  private uint vertexNormalTotal_;
  private uint meshesPointer_;
  private uint materialsPointer_;
  private ushort meshTotal_;
  private ushort materialTotal_;
  public Vector3 Center { get; set; }
  public float Radius { get; set; }
  private uint null_;

  [RAtPointerOrNull(nameof(verticesPointer_),
                     PointerOriginMember = nameof(Key_),
                     NullIfZeroResolved = true)]
  [RElementCount(nameof(vertexNormalTotal_))]
  private Vector3[]? vertices_;

  [RAtPointerOrNull(nameof(normalsPointer_),
                     PointerOriginMember = nameof(Key_),
                     NullIfZeroResolved = true)]
  [RElementCount(nameof(vertexNormalTotal_))]
  public Vector3[]? Normals { get; set; }

  [RAtPointerOrNull(nameof(meshesPointer_),
                     PointerOriginMember = nameof(Key_),
                     NullIfZeroResolved = true)]
  [RElementCount(nameof(meshTotal_))]
  private Mesh[]? meshes_;

  [RAtPointerOrNull(nameof(materialsPointer_),
                     PointerOriginMember = nameof(Key_),
                     NullIfZeroResolved = true)]
  [RElementCount(nameof(materialTotal_))]
  private Material[]? materials_;

  [Ignore]
  public Vector3[] Vertices => this.vertices_ ?? [];

  [Ignore]
  public Mesh[] Meshes => this.meshes_ ?? [];

  [Ignore]
  public Material[] Materials => this.materials_ ?? [];
}