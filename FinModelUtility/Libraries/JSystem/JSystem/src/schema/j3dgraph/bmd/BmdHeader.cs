using schema.binary;
using schema.binary.attributes;


namespace jsystem.schema.j3dgraph.bmd;

[BinarySchema]
[Magic("J3D2bmd3")]
public sealed partial class BmdHeader : IBinaryConvertible {
  [WSizeOfStream]
  public uint FileSize;

  public uint NrSections;
  public readonly byte[] Padding = new byte[16];
}