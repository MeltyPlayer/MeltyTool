using System.Collections;

using gx;
using gx.displayList;

using schema.binary;
using schema.binary.attributes;

namespace sysdolphin.schema.mesh;

public sealed partial class VertexDescriptors
    : IVertexDescriptor, IBinaryDeserializable {
  private readonly Dictionary<GxVertexAttribute, VertexDescriptor> map_ = new();

  private IEnumerable<(GxVertexAttribute, GxAttributeType?, GxColorComponentType
      ?)> cachedEnumerable_;

  public uint Value { get; set; }

  IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();

  public IEnumerator<(GxVertexAttribute, GxAttributeType?, GxColorComponentType?
      )> GetEnumerator()
    => this.cachedEnumerable_.GetEnumerator();

  public void Read(IBinaryReader br) {
    var descriptors = br.ReadNew<VertexDescriptorList_>().Items;
    this.map_.Clear();
    foreach (var vertexDescriptor in descriptors) {
      this.map_[vertexDescriptor.Attribute] = vertexDescriptor;
    }

    this.cachedEnumerable_
        = descriptors.Select(v => (
                                 v.Attribute,
                                 (GxAttributeType?) v.AttributeType,
                                 (GxColorComponentType?) v.ColorComponentType));
  }

  public VertexDescriptor? this[GxVertexAttribute attribute] {
    get {
      this.map_.TryGetValue(attribute, out var vertexDescriptor);
      return vertexDescriptor;
    }
  }

  [BinarySchema]
  private sealed partial class VertexDescriptorList_ : IBinaryDeserializable {
    private static bool IsNullDescriptor_(VertexDescriptor descriptor)
      => descriptor.Attribute == GxVertexAttribute.NULL;

    [UntilPredicate(nameof(IsNullDescriptor_))]
    public List<VertexDescriptor> Items { get; } = [];
  }
}