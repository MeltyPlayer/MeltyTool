using schema.binary;
using schema.binary.attributes;

namespace hm64.schema.objects;

[BinarySchema]
public partial class Group : IBinaryDeserializable {
  public byte SpriteIndex { get; set; }

  [ElementCount(IntegerType.Byte)]
  public Instance[] Instances { get; set; }
}