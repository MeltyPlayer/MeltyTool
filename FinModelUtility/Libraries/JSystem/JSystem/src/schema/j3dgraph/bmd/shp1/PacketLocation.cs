using schema.binary;


namespace jsystem.schema.j3dgraph.bmd.shp1;

[BinarySchema]
public sealed partial class PacketLocation : IBinaryConvertible {
  public uint Size;
  public uint Offset;
}