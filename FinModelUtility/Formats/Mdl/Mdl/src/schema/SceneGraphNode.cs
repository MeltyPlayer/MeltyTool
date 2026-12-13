using schema.binary;
using schema.binary.attributes;

namespace mdl.schema {
  [BinarySchema]
  [PadEnd(4)]
  public sealed partial class SceneGraphNode : IBinaryConvertible {
    public ushort InverseMatrixIndex { get; set; }
    public ushort ChildIndexShift { get; set; }
    public ushort SiblingIndexShift { get; set; }
    [PadStart(2)]
    public ushort DrawElementCount { get; set; }
    public ushort DrawElementBeginIndex { get; set; }
  }
}