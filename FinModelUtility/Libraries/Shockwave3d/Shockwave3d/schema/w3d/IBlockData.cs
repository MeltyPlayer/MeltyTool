using schema.binary;

namespace shockwave3d.schema.w3d;

public enum BlockType : uint {
  UNKNOWN_1 = 0xFFFFFF01,
  UNKNOWN_2 = 0xFFFFFF02,
  MATERIAL = 0xFFFFFF10,
  TEXTURE_DECLARATION = 0xFFFFFF20,
  TEXTURE_DATA = 0xFFFFFF21,
  SHADER = 0xFFFFFF36,
  MESH_DECLARATION = 0xFFFFFF45,
  MODEL_B = 0xFFFFFF47,
  MESH = 0xFFFFFF49,
  UNKNOWN_50 = 0xFFFFFF50,
  LINE_NODE = 0xFFFFFF70,
  LIGHT = 0xFFFFFF71,
  NODE = 0xFFFFFF72,
  CAMERA = 0xFFFFFF74,
}

public interface IBlockData : IBinaryConvertible {
  BlockType Type { get; }
}

public interface INamedBlockData : IBlockData {
  string Name { get; }
}

