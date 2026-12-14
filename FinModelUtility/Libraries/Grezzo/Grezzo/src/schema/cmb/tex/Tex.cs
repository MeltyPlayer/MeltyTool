using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.cmb.tex;

[BinarySchema]
[Magic("tex ")]
[BasePositionScope]
public sealed partial class Tex : IBinaryConvertible {
  [WSizeOfBasePositionScope]
  private uint chunkSize_;

  [ElementCount<uint>]
  public Texture[] textures { get; private set; }
}