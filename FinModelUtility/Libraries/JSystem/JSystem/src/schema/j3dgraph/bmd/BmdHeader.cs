using schema.binary;
using schema.binary.attributes;


namespace jsystem.schema.j3dgraph.bmd;

[BinarySchema]
[Magic("J3D2bmd3")]
[PadEnd(16)]
public sealed partial class BmdHeader : IBinaryConvertible {
  [WSizeOfStream]
  public uint FileSize;

  public uint NrSections;
}