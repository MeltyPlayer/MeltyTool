using fin.schema.data;

using jsystem.schema.jutility.bti;

using schema.binary;
using schema.binary.attributes;


namespace jsystem.schema.j3dgraph.bmd.tex1;

[BinarySchema]
[BasePositionScope]
[Endianness(Endianness.BigEndian)]
public partial class Tex1 : IBinaryConvertible {
  private readonly AutoStringMagicUInt32SizedSection<Tex1Data> impl_ =
      new("TEX1") {TweakReadSize = -8};

  [Ignore]
  public Tex1Data Data => this.impl_.Data;
}

[BinarySchema]
public sealed partial class Tex1Data : IBinaryConvertible {
  [WElementCountOf(nameof(textureHeaders_))]
  private ushort textureCount_;

  private readonly ushort padding_ = ushort.MaxValue;

  [WPointerToOrNull(nameof(textureHeaders_))]
  private uint textureHeaderOffset_;

  [WPointerTo(nameof(StringTable))]
  private uint stringTableOffset_;

  [RElementCount(nameof(textureCount_))]
  [RAtPointerOrNull(nameof(textureHeaderOffset_))]
  private Bti[]? textureHeaders_;

  [Ignore]
  public Bti[] TextureHeaders => this.textureHeaders_ ?? [];

  [RAtPointer(nameof(stringTableOffset_))]
  public readonly StringTable StringTable = new();
}