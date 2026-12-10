using System.Numerics;
using System.Text;

using schema.binary;
using schema.binary.attributes;

namespace rollingMadness.schema;

[BinarySchema]
public sealed partial class AseMesh : IBinaryConvertible {
  [SequenceLength(SchemaIntegerType.UINT32)]
  public AseString[] ImageNames { get; set; }

  [SequenceLength(SchemaIntegerType.UINT32)]
  public AseString[] LightmapNames { get; set; }

  public uint Unk0 { get; set; }
  public uint Unk1 { get; set; }

  [SequenceLength(SchemaIntegerType.UINT32)]
  public Vertex[] Vertices { get; set; }

  [SequenceLength(SchemaIntegerType.UINT32)]
  public UvData[] UvDatas { get; set; }

  [SequenceLength(SchemaIntegerType.UINT32)]
  public Triangle[] Triangles { get; set; }
}

[BinarySchema]
public sealed partial class AseString : IBinaryConvertible {
  private readonly char openQuote_ = '"';

  [Ignore]
  public string Value { get; set; }

  [ReadLogic]
  private void ReadValue_(IBinaryReader br) {
    var sb = new StringBuilder();
    while (!br.Eof) {
      var c = br.ReadChar();
      if (c == '"') {
        break;
      }

      sb.Append(c);
    }

    this.Value = sb.ToString();
  }

  [WriteLogic]
  private void WriteValue_(IBinaryWriter bw) {
    bw.WriteString(this.Value);
    bw.WriteChar('"');
  }
}

[BinarySchema]
public sealed partial class Vertex : IBinaryConvertible {
  public Vector3 Position { get; set; }
  public Vector3 Normal { get; set; }
}

[BinarySchema]
public sealed partial class UvData : IBinaryConvertible {
  public Vector2 Uv0 { get; set; }
  public Vector2 Uv1 { get; set; }
  public Vector2 LightmapUv { get; set; }
}

[BinarySchema]
public sealed partial class Triangle : IBinaryConvertible {
  public uint Vertex1 { get; set; }
  public uint Vertex2 { get; set; }
  public uint Vertex3 { get; set; }
  public int MainTextureIndex { get; set; }
  public int DecalTextureIndex { get; set; }
  public int LightmapIndex { get; set; }
  public int Unk3 { get; set; }
}