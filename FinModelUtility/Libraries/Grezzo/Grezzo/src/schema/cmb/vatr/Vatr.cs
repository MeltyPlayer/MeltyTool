using schema.binary;
using schema.binary.attributes;

namespace grezzo.schema.cmb.vatr;

[BinarySchema]
[Magic("vatr")]
[BasePositionScope]
[WEmitDeferredAtEnd("vatrData")]
public partial class Vatr : IBinaryConvertible {
  [InjectFromContext]
  private Version version_ { get; set; }

  [WSizeOfBasePositionScope]
  public uint chunkSize;
  // i.e., vertex count of model
  public uint maxIndex;

  // Basically just used to get each attribute into it's own byte[] (We won't
  // be doing that here)
  public readonly AttributeSlice position = new();
  public readonly AttributeSlice normal = new();

  [RIf(nameof(version_), IfCompare.Greater, Version.OCARINA_OF_TIME_3D)]
  public AttributeSlice? tangent;
    
  public readonly AttributeSlice color = new();
  public readonly AttributeSlice uv0 = new();
  public readonly AttributeSlice uv1 = new();
  public readonly AttributeSlice uv2 = new();
  public readonly AttributeSlice bIndices = new();
  public readonly AttributeSlice bWeights = new();
}