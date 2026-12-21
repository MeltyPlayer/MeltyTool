using schema.binary;
using schema.binary.attributes;

namespace hpcos.schema.gdt;

/// <summary>
///   A section of a GDT file, as referenced by one of its GEO's subfiles.
/// </summary>
[BinarySchema]
public sealed partial class GdtSection : IBinaryDeserializable {
  [SkipToPosition(0x18)]
  public int MeshCount { get; private set; }

  [RPosition]
  private long meshesPtrPos_;

  private int meshesRelOffset_;

  [Ignore]
  public long MeshesOffset => this.meshesPtrPos_ + this.meshesRelOffset_;
}
