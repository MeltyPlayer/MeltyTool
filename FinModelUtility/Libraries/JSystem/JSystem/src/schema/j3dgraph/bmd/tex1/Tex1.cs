using fin.schema.data;

using jsystem.schema.jutility.bti;

using schema.binary;
using schema.binary.attributes;


namespace jsystem.schema.j3dgraph.bmd.tex1;

[BinarySchema]
[PositionOrigin]
public partial class Tex1 : IBinaryConvertible {
  private readonly AutoStringMagicUInt32SizedSection<Tex1Data> impl_ =
      new("TEX1") {TweakReadSize = -8};

  [Ignore]
  public Tex1Data Data => this.impl_.Data;
}

[BinarySchema]
public sealed partial class Tex1Data : IBinaryConvertible {
  [WElementCountOf(nameof(TextureHeaders))]
  private ushort textureCount_;

  private readonly ushort padding_ = ushort.MaxValue;

  [WPointerTo(nameof(TextureHeaders))]
  private uint textureHeaderOffset_;

  [WPointerTo(nameof(StringTable))]
  private uint stringTableOffset_;

  [RElementCount(nameof(textureCount_))]
  [RAtPointer(nameof(textureHeaderOffset_))]
  public Bti[] TextureHeaders;

  [RAtPointer(nameof(stringTableOffset_))]
  public readonly StringTable StringTable = new();
}