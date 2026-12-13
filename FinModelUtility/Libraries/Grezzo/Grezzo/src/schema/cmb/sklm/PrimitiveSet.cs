using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.cmb.sklm;

[BinarySchema]
[Magic("prms")]
public sealed partial class PrimitiveSet : IBinaryConvertible {
  public uint chunkSize;

  // Actually an array but more than one is never used
  public readonly uint primitiveCount = 1;
    
  public SkinningMode skinningMode;

  [WElementCountOf(nameof(boneTable))]
  private ushort boneTableCount;
  public uint boneTableOffset;
  public uint primitiveOffset;

  [RElementCount(nameof(boneTableCount))]
  public short[] boneTable;

  [AlignStart(4)] public readonly Primitive primitive = new();
}