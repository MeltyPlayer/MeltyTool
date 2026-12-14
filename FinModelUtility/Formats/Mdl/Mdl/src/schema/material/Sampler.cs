using fin.schema;

using schema.binary;

namespace mdl.schema.material {
  [BinarySchema]
  public sealed partial class Sampler : IBinaryConvertible {
    public ushort TextureIndex { get; set; }
    [Unknown]
    public ushort UnknownIndex { get; set; }
    public byte WrapU { get; set; }
    public byte WrapV { get; set; }
    [Unknown]
    public byte Unk1 { get; set; }
    [Unknown]
    public byte Unk2 { get; set; }
  }
}