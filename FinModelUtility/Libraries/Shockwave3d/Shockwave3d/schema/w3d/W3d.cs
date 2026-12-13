using System.Collections.Generic;
using System.Linq;

using schema.binary;
using schema.binary.attributes;

namespace shockwave3d.schema.w3d;

/// <summary>
///   Shamelessly stolen from:
///   https://github.com/HenriqueHartmann/speed-racer-great-plan-reimagined/blob/9dee5af5a6d0996e25fc240c31273dbd5873e3f3/tools/w3d/ifx.py
/// </summary>
[BinarySchema]
[Magic("IFX\0")]
[ChunkLoop(typeof(BlockType), IntegerType.UInt32, Align = 4)]
public sealed partial class W3d : IBinaryDeserializable {
  public uint Version { get; set; }
  public uint Field3 { get; set; }
  public uint Size { get; set; }

  [Chunk(BlockType.MATERIAL)]
  public List<MaterialBlockData> Materials { get; } = [];

  [Chunk(BlockType.TEXTURE_DECLARATION)]
  public List<TextureDeclarationBlockData> TextureDeclarations { get; } = [];

  [Chunk(BlockType.TEXTURE_DATA)]
  public List<TextureDataBlockData> TextureDatas { get; } = [];

  [Chunk(BlockType.SHADER)]
  public List<ShaderBlockData> Shaders { get; } = [];

  [Chunk(BlockType.MESH_DECLARATION)]
  public List<MeshDeclarationBlockData> MeshDeclarations { get; } = [];

  [Chunk(BlockType.MODEL_B)]
  public List<ModelBBlockData> ModelBs { get; } = [];

  [Chunk(BlockType.MESH)]
  public List<MeshBlockData> Meshes { get; } = [];

  [Chunk(BlockType.LINE_NODE)]
  public List<LineNodeBlockData> LineNodes { get; } = [];

  [Chunk(BlockType.LIGHT)]
  public List<LightBlockData> Lights { get; } = [];

  [Chunk(BlockType.NODE)]
  public List<NodeBlockData> Nodes { get; } = [];

  [Chunk(BlockType.CAMERA)]
  public List<CameraBlockData> Cameras { get; } = [];

  [Ignore]
  public IEnumerable<IBlockData> Blocks
    => this.Materials.Cast<IBlockData>()
           .Concat(this.TextureDeclarations)
           .Concat(this.TextureDatas)
           .Concat(this.Shaders)
           .Concat(this.MeshDeclarations)
           .Concat(this.ModelBs)
           .Concat(this.Meshes)
           .Concat(this.LineNodes)
           .Concat(this.Lights)
           .Concat(this.Nodes)
           .Concat(this.Cameras);
}
