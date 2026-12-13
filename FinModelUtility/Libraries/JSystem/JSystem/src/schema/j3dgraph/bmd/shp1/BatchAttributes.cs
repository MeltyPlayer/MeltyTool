using System.Collections;
using System.Collections.Generic;

using gx;
using gx.displayList;

using schema.binary;
using schema.binary.attributes;


namespace jsystem.schema.j3dgraph.bmd.shp1;

[BinarySchema]
public partial struct BatchAttributeEntry : IBinaryConvertible {
  public GxVertexAttribute Attribute { get; set; }
  public GxAttributeType DataType { get; set; }
}

[BinarySchema]
public sealed partial class BatchAttributes : IVertexDescriptor, IBinaryConvertible {
  [UntilPredicate(nameof(IsNullAttribute_), IncludeTerminator = true)]
  private BatchAttributeEntry[] entries_;

  [Ignore]
  public uint Value { get; set; }

  [Ignore]
  internal int ByteLength => this.entries_.Length * 8;

  private static bool IsNullAttribute_(BatchAttributeEntry entry)
    => entry.Attribute == GxVertexAttribute.NULL;

  IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();

  public IEnumerator<(GxVertexAttribute, GxAttributeType?, GxColorComponentType?)> GetEnumerator() {
    foreach (var entry in this.entries_) {
      if (entry.Attribute != GxVertexAttribute.NULL) {
        yield return (entry.Attribute, entry.DataType, null);
      }
    }
  }
}