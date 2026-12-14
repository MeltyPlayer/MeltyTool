using schema.binary;
using schema.binary.attributes;

namespace ttyd.schema.model.blocks;

[BinarySchema]
public sealed partial class Group : IBinaryConvertible {
  [CharCount(64)]
  public string Name { get; set; }

  public int NextGroupIndex { get; set; }
  public int ChildGroupIndex { get; set; }

  public int SceneGraphObjectIndex { get; set; }
  public int VisibilityGroupIndex { get; set; }
  public int TransformBaseIndex { get; set; }

  [IntegerFormat<uint>]
  public bool IsJoint { get; set; }

  public override string ToString()
    => $"{this.Name}, scene graph object: {this.SceneGraphObjectIndex}";
}