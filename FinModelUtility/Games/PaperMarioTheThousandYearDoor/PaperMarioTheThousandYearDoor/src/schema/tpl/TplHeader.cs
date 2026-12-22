using schema.binary;

namespace ttyd.schema.tpl;

[BinarySchema]
public sealed partial class TplHeader : IBinaryConvertible {
  private readonly uint magic = 0x0020AF30;
  public int NumTextures { get; private set; }
  public uint HeaderSize { get; private set; }
}