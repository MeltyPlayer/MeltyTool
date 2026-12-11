using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.cmb.sklm;

[BinarySchema]
public sealed partial class Mshs : IBinaryDeserializable {
  public readonly string magic = "mshs";
  public uint chunkSize;

  [WElementCountOf(nameof(Meshes))]
  private uint meshCount_;

  // The remainder are translucent meshes and always packed at the end
  public ushort opaqueMeshCount; 
  public ushort idCount;
    
  // Note: Mesh order = draw order
  [RElementCount(nameof(meshCount_))]
  public Mesh[] Meshes { get; set; }
}