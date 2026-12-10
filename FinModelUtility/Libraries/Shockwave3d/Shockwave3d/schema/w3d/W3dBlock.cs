using fin.schema.data;

using schema.binary;
using schema.binary.attributes;

namespace shockwave3d.schema.w3d;

public enum BlockType : byte {
  UNKNOWN_1 = 1,
  UNKNOWN_2 = 2,
  MATERIAL = 0x10,
  TEXTURE_DECLARATION = 0x20,
  TEXTURE_DATA = 0x21,
  SHADER = 0x36,
  MESH_DECLARATION = 0x45,
  MODEL_B = 0x47,
  MESH = 0x49,
  UNKNOWN_50 = 0x50,
  LINE_NODE = 0x70,
  LIGHT = 0x71,
  NODE = 0x72,
  CAMERA = 0x74,
}

public interface IBlockData : IBinaryConvertible {
  BlockType Type { get; }
}

public interface INamedBlockData : IBlockData {
  string Name { get; }
}

[BinarySchema]
public sealed partial class W3dBlock : IBinaryConvertible {
  private SwitchMagicUInt32SizedSection<byte, IBlockData> impl_
      = new(new ConfigImpl());

  [Ignore]
  public IBlockData Data => this.impl_.Data;

  private class ConfigImpl : ISwitchMagicConfig<byte, IBlockData> {
    public byte ReadMagic(IBinaryReader br) => (byte) (br.ReadUInt32() & 0xFF);

    public void WriteMagic(IBinaryWriter bw, byte magic)
      => bw.WriteUInt32((uint) (0xFFFFFF00 | magic));

    public byte GetMagic(IBlockData data) => (byte) data.Type;

    public IBlockData CreateData(byte magic) => (BlockType) magic switch {
        BlockType.MATERIAL => new MaterialBlockData(),
        BlockType.TEXTURE_DECLARATION => new TextureDeclarationBlockData(),
        BlockType.TEXTURE_DATA => new TextureDataBlockData(),
        BlockType.SHADER => new ShaderBlockData(),
        BlockType.MESH_DECLARATION => new MeshDeclarationBlockData(),
        BlockType.MODEL_B => new ModelBBlockData(),
        BlockType.MESH => new MeshBlockData(),
        BlockType.LINE_NODE => new LineNodeBlockData(),
        BlockType.LIGHT => new LightBlockData(),
        BlockType.NODE => new NodeBlockData(),
        BlockType.CAMERA => new CameraBlockData(),
        _ => new UnknownBlockData((BlockType) magic),
    };
  }
}