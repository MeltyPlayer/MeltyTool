using System.Collections;
using System.Collections.Generic;

using gx;
using gx.displayList;

using schema.binary;
using schema.binary.attributes;


namespace jsystem.schema.j3dgraph.bmd.shp1;

[BinarySchema]
public sealed partial class BatchAttributes : IVertexDescriptor, IBinaryDeserializable {
  [Ignore]
  private readonly LinkedList<(GxVertexAttribute, GxAttributeType?, GxColorComponentType?)> impl_
      = [];

  [Ignore]
  public uint Value { get; set; }

  IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();

  public IEnumerator<(GxVertexAttribute, GxAttributeType?, GxColorComponentType?)> GetEnumerator()
    => this.impl_.GetEnumerator();

  [ReadLogic]
  private void ReadImpl_(IBinaryReader br) {
    this.impl_.Clear();

    GxVertexAttribute attribute;
    do {
      attribute = (GxVertexAttribute) br.ReadUInt32();
      var dataType = (GxAttributeType) br.ReadUInt32();

      this.impl_.AddLast((attribute, dataType, null));
    } while (attribute != GxVertexAttribute.NULL);

    this.impl_.RemoveLast();
  }
}