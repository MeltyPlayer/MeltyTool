namespace modl.schema.modl.common;

public sealed class BwMesh {
  public uint Flags { get; set; }
  public uint MaterialIndex { get; set; }
  public List<BwTriangleStrip> TriangleStrips { get; set; }
}

public sealed class BwTriangleStrip {
  public IReadOnlyList<BwVertexAttributeIndices> VertexAttributeIndicesList {
    get;
    set;
  }
}

public struct BwVertexAttributeIndices {
  public ushort PositionIndex { get; set; }
  public ushort? NormalIndex { get; set; }
  public ushort? Color0Index { get; set; }
  public int? NodeIndex { get; set; }
  public required ushort?[] TexCoordIndices { get; init; }
}