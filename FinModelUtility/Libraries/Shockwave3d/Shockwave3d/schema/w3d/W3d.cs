using System.Collections.Generic;

using schema.binary;
using schema.binary.attributes;

namespace shockwave3d.schema.w3d;

/// <summary>
///   Shamelessly stolen from:
///   https://github.com/HenriqueHartmann/speed-racer-great-plan-reimagined/blob/9dee5af5a6d0996e25fc240c31273dbd5873e3f3/tools/w3d/ifx.py
/// </summary>
[BinarySchema]
[Magic("IFX\0")]
[Chunks<BlockType>(IntegerType.UInt32, Align = 4)]
public sealed partial class W3d : IBinaryConvertible {
  public uint Version { get; set; }
  public uint Field3 { get; set; }
  public uint Size { get; set; }

  [ChunkCase(BlockType.MATERIAL)]
  public partial IReadOnlyList<MaterialBlockData> Materials { get; }

  [ChunkCase(BlockType.TEXTURE_DECLARATION)]
  public partial IReadOnlyList<TextureDeclarationBlockData> TextureDeclarations { get; }

  [ChunkCase(BlockType.TEXTURE_DATA)]
  public partial IReadOnlyList<TextureDataBlockData> TextureDatas { get; }

  [ChunkCase(BlockType.SHADER)]
  public partial IReadOnlyList<ShaderBlockData> Shaders { get; }

  [ChunkCase(BlockType.MESH_DECLARATION)]
  public partial IReadOnlyList<MeshDeclarationBlockData> MeshDeclarations { get; }

  [ChunkCase(BlockType.MODEL_B)]
  public partial IReadOnlyList<ModelBBlockData> ModelBs { get; }

  [ChunkCase(BlockType.MESH)]
  public partial IReadOnlyList<MeshBlockData> Meshes { get; }

  [ChunkCase(BlockType.LINE_NODE)]
  public partial IReadOnlyList<LineNodeBlockData> LineNodes { get; }

  [ChunkCase(BlockType.LIGHT)]
  public partial IReadOnlyList<LightBlockData> Lights { get; }

  [ChunkCase(BlockType.NODE)]
  public partial IReadOnlyList<NodeBlockData> Nodes { get; }

  [ChunkCase(BlockType.CAMERA)]
  public partial IReadOnlyList<CameraBlockData> Cameras { get; }
}
