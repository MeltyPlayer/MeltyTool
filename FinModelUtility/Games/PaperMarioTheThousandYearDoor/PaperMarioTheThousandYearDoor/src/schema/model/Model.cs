using System.Numerics;

using fin.schema.color;

using schema.binary;
using schema.binary.attributes;

using ttyd.schema.model.blocks;

namespace ttyd.schema.model;

[BinarySchema]
public sealed partial class Model : IBinaryDeserializable {
  public Header Header { get; } = new();

  [Ignore]
  private uint GroupOffset_ => this.Header.GetOffset(BlockType.GROUP);

  [Ignore]
  private int GroupCount_ => this.Header.GetCount(BlockType.GROUP);

  [RAtPointer(nameof(GroupOffset_))]
  [RElementCount(nameof(GroupCount_))]
  public Group[] Groups { get; private set; }

  [Ignore]
  private uint SceneGraphObjectOffset_
    => this.Header.GetOffset(BlockType.SCENE_GRAPH_OBJECT);

  [Ignore]
  private int SceneGraphObjectCount_
    => this.Header.GetCount(BlockType.SCENE_GRAPH_OBJECT);

  [RAtPointer(nameof(SceneGraphObjectOffset_))]
  [RElementCount(nameof(SceneGraphObjectCount_))]
  public SceneGraphObject[] SceneGraphObjects { get; private set; }

  [Ignore]
  private uint GroupTransformOffset_
    => this.Header.GetOffset(BlockType.GROUP_TRANSFORM);

  [Ignore]
  private int GroupTransformCount_
    => this.Header.GetCount(BlockType.GROUP_TRANSFORM);

  [RAtPointer(nameof(GroupTransformOffset_))]
  [RElementCount(nameof(GroupTransformCount_))]
  public float[] GroupTransforms { get; private set; }

  [Ignore]
  private uint MeshOffset_ => this.Header.GetOffset(BlockType.MESH);

  [Ignore]
  private int MeshCount_ => this.Header.GetCount(BlockType.MESH);

  [RAtPointer(nameof(MeshOffset_))]
  [RElementCount(nameof(MeshCount_))]
  public Mesh[] Meshes { get; private set; }

  [Ignore]
  private uint PolygonOffset_ => this.Header.GetOffset(BlockType.POLYGON);

  [Ignore]
  private int PolygonCount_ => this.Header.GetCount(BlockType.POLYGON);

  [RAtPointer(nameof(PolygonOffset_))]
  [RElementCount(nameof(PolygonCount_))]
  public Polygon[] Polygons { get; private set; }

  [Ignore]
  private uint TextureOffset_ => this.Header.GetOffset(BlockType.TEXTURE);

  [Ignore]
  private int TextureCount_ => this.Header.GetCount(BlockType.TEXTURE);

  [RAtPointer(nameof(TextureOffset_))]
  [RElementCount(nameof(TextureCount_))]
  public Texture[] Textures { get; private set; }

  [Ignore]
  private uint SamplerOffset_ => this.Header.GetOffset(BlockType.SAMPLER);

  [Ignore]
  private int SamplerCount_ => this.Header.GetCount(BlockType.SAMPLER);

  [RAtPointer(nameof(SamplerOffset_))]
  [RElementCount(nameof(SamplerCount_))]
  public Sampler[] TextureMaps { get; private set; }

  [Ignore]
  private uint VertexOffset_ => this.Header.GetOffset(BlockType.VERTEX_POSITION);

  [Ignore]
  private int VertexCount_ => this.Header.GetCount(BlockType.VERTEX_POSITION);

  [RAtPointer(nameof(VertexOffset_))]
  [RElementCount(nameof(VertexCount_))]
  public Vector3[] Vertices { get; private set; }

  [Ignore]
  private uint VertexIndexOffset_
    => this.Header.GetOffset(BlockType.VERTEX_POSITION_INDEX);

  [Ignore]
  private int VertexIndexCount_
    => this.Header.GetCount(BlockType.VERTEX_POSITION_INDEX);

  [RAtPointer(nameof(VertexIndexOffset_))]
  [RElementCount(nameof(VertexIndexCount_))]
  public int[] VertexIndices { get; private set; }

  [Ignore]
  private uint NormalOffset_ => this.Header.GetOffset(BlockType.NORMAL);

  [Ignore]
  private int NormalCount_ => this.Header.GetCount(BlockType.NORMAL);

  [RAtPointer(nameof(NormalOffset_))]
  [RElementCount(nameof(NormalCount_))]
  public Vector3[] Normals { get; private set; }

  [Ignore]
  private uint NormalIndexOffset_
    => this.Header.GetOffset(BlockType.POLYGON_NORMAL_MAP);

  [Ignore]
  private int NormalIndexCount_
    => this.Header.GetCount(BlockType.POLYGON_NORMAL_MAP);

  [RAtPointer(nameof(NormalIndexOffset_))]
  [RElementCount(nameof(NormalIndexCount_))]
  public int[] NormalIndices { get; private set; }

  [Ignore]
  private uint ColorOffset_ => this.Header.GetOffset(BlockType.COLOR);

  [Ignore]
  private int ColorCount_ => this.Header.GetCount(BlockType.COLOR);

  [RAtPointer(nameof(ColorOffset_))]
  [RElementCount(nameof(ColorCount_))]
  public Rgba32[] Colors { get; private set; }

  [Ignore]
  private uint ColorIndexOffset_
    => this.Header.GetOffset(BlockType.POLYGON_COLOR_MAP);

  [Ignore]
  private int ColorIndexCount_
    => this.Header.GetCount(BlockType.POLYGON_COLOR_MAP);

  [RAtPointer(nameof(ColorIndexOffset_))]
  [RElementCount(nameof(ColorIndexCount_))]
  public int[] ColorIndices { get; private set; }

  [Ignore]
  private uint TexCoordOffset_ => this.Header.GetOffset(BlockType.TEX_COORD);

  [Ignore]
  private int TexCoordCount_ => this.Header.GetCount(BlockType.TEX_COORD);

  [RAtPointer(nameof(TexCoordOffset_))]
  [RElementCount(nameof(TexCoordCount_))]
  public Vector2[] TexCoords { get; private set; }

  [Ignore]
  private uint TexCoordIndexOffset_
    => this.Header.GetOffset(BlockType.POLYGON_TEX_COORD_0_MAP);

  [Ignore]
  private int TexCoordIndexCount_
    => this.Header.GetCount(BlockType.POLYGON_TEX_COORD_0_MAP);

  [RAtPointer(nameof(TexCoordIndexOffset_))]
  [RElementCount(nameof(TexCoordIndexCount_))]
  public int[] TexCoordIndices { get; private set; }

  [Ignore]
  private uint GroupVisibilityOffset_
    => this.Header.GetOffset(BlockType.GROUP_VISIBILITY);

  [Ignore]
  private int GroupVisibilityCount_
    => this.Header.GetCount(BlockType.GROUP_VISIBILITY);

  [RAtPointer(nameof(GroupVisibilityOffset_))]
  [RElementCount(nameof(GroupVisibilityCount_))]
  [IntegerFormat<sbyte>]
  public bool[] GroupVisibilities { get; set; }

  [Ignore]
  private uint AnimationOffset_ => this.Header.GetOffset(BlockType.ANIMATION);

  [Ignore]
  private int AnimationCount_ => this.Header.GetCount(BlockType.ANIMATION);

  [RAtPointer(nameof(AnimationOffset_))]
  [RElementCount(nameof(AnimationCount_))]
  public Animation[] Animations { get; private set; }
}