using schema.binary;
using schema.binary.attributes;


namespace marioartist.schema;

[BinarySchema]
public sealed partial class UnkSection5 : IBinaryConvertible {
  public SubUnkSection5[] Subs { get; }
    = Enumerable.Range(0, 4)
                .Select(_ => new SubUnkSection5())
                .ToArray();
}

[BinarySchema]
public sealed partial class SubUnkSection5 : IBinaryConvertible {
  public uint MeshDefinitionRamAddress { get; set; }
  public int ChosenPartId { get; set; }

  [IntegerFormat<uint>]
  public bool IsEnabled { get; set; }

  public uint Unk1 { get; set; }
  public uint Unk2 { get; set; }
}